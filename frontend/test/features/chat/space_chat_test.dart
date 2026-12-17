import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:guardou/api/generated/models/chat_message_entry.dart';
import 'package:guardou/api/generated/models/conflict_policy.dart';
import 'package:guardou/api/generated/models/item_entry.dart';
import 'package:guardou/api/generated/models/item_kind.dart';
import 'package:guardou/api/generated/models/item_type.dart';
import 'package:guardou/api/generated/models/preview_size.dart';
import 'package:guardou/api/generated/models/space_entry.dart';
import 'package:guardou/api/generated/models/space_summary.dart';
import 'package:guardou/api/generated/models/user_summary.dart';
import 'package:guardou/core/api/api_problem.dart';
import 'package:guardou/core/browser/browser_files.dart';
import 'package:guardou/core/realtime/realtime_event.dart';
import 'package:guardou/features/chat/chat_composer.dart';
import 'package:guardou/features/chat/chat_draft_controller.dart';
import 'package:guardou/features/chat/chat_media_grid.dart';
import 'package:guardou/features/chat/chat_message_tile.dart';
import 'package:guardou/features/chat/space_chat_view.dart';
import 'package:guardou/features/uploads/uploads_service.dart';
import 'package:mocktail/mocktail.dart';

import '../../helpers/test_app.dart';

class _MockUploads extends Mock implements UploadsService {}

void main() {
  setUpAll(() => registerFallbackValue(CancelToken()));
  final pixel = base64Decode(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=',
  );

  const bob = UserSummary(
    id: 'bob-id',
    username: 'bob',
    displayName: 'Bob Jones',
    email: 'bob@example.com',
    hasPicture: false,
  );
  const admin = UserSummary(
    id: 'admin-id',
    username: 'admin',
    displayName: 'Admin User',
    email: 'admin@example.com',
    hasPicture: false,
  );
  const summary = SpaceSummary(id: 'space-id', name: 'Family', icon: 'home', color: 'green', encrypted: false);
  final root = testEntry('Family', id: 'space-root', parentId: null, kind: ItemKind.folder, space: summary);
  final plan = testEntry('plan.pdf', id: 'plan-id', parentId: 'space-root', size: 2048);
  SpaceEntry family({int unread = 0}) => SpaceEntry(
    id: 'space-id',
    name: 'Family',
    icon: 'home',
    color: 'green',
    encrypted: false,
    locked: false,
    root: root,
    owner: bob,
    members: const [],
    canManage: false,
    trashedItems: 0,
    unreadMessages: unread,
  );
  final hello = ChatMessageEntry(
    id: 1,
    sender: bob,
    created: DateTime.utc(2026, 12, 14, 10),
    text: 'Hello family',
    attachments: [plan],
  );

  Future<FakeRealtimeConnection> pumpChat(
    WidgetTester tester,
    MockChatService chat, {
    String location = '/spaces/space-id/chat',
    Size size = const Size(1280, 800),
    int unread = 0,
  }) async {
    final realtime = FakeRealtimeConnection();
    final files = stubFiles(folders: {'space-root': testFolder(root, const [], space: summary)});
    when(() => files.preview(any(), PreviewSize.thumbnail, any())).thenAnswer((_) async => pixel);
    await pumpRoutedApp(
      tester,
      location: location,
      size: size,
      overrides: serviceOverrides(
        auth: MockAuthService(),
        files: files,
        spaces: stubSpaces(spaces: [family(unread: unread)]),
        chat: chat,
        realtime: realtime,
      ),
    );
    return realtime;
  }

  for (final (name, size) in [('landscape', const Size(1280, 800)), ('portrait', const Size(390, 844))]) {
    testWidgets('shows the messages and sends a message in $name', (tester) async {
      final chat = stubChat(messages: [hello]);
      when(() => chat.send('space-id', 'Hi Bob', const [])).thenAnswer(
        (_) async => ChatMessageEntry(
          id: 2,
          sender: admin,
          created: DateTime.utc(2026, 12, 14, 11),
          text: 'Hi Bob',
          attachments: const [],
        ),
      );
      await pumpChat(tester, chat, size: size);

      expect(find.text('Hello family'), findsOneWidget);
      expect(find.textContaining('Bob Jones', findRichText: true), findsOneWidget);
      expect(find.text('plan.pdf'), findsOneWidget);

      await tester.enterText(
        find.descendant(of: find.byType(ChatComposer), matching: find.byType(TextField)),
        'Hi Bob',
      );
      await tester.pump();
      await tester.tap(find.byIcon(FluentIcons.send_24_regular));
      await tester.pumpAndSettle();

      expect(find.text('Hi Bob'), findsOneWidget);
      verify(() => chat.send('space-id', 'Hi Bob', const [])).called(1);
      verify(() => chat.typing('space-id')).called(1);
    });
  }

  testWidgets('acknowledges only submitted attachments after leaving chat', (tester) async {
    final chat = stubChat();
    final pending = Completer<ChatMessageEntry>();
    when(() => chat.send(summary.id, '', [plan.id])).thenAnswer((_) => pending.future);
    final container = await pumpRoutedApp(
      tester,
      location: '/spaces/space-id/chat',
      size: const Size(390, 844),
      overrides: serviceOverrides(
        auth: MockAuthService(),
        chat: chat,
        spaces: stubSpaces(spaces: [family()]),
      ),
    );
    final draft = container.read(chatDraftProvider(summary.id).notifier)..addExisting([plan]);
    await tester.pump();
    await tester.tap(find.byIcon(FluentIcons.send_24_regular));
    await tester.pumpWidget(const SizedBox.shrink());
    await tester.pumpAndSettle();
    final other = testEntry('other.pdf', id: 'later');
    draft.addExisting([other]);
    pending.complete(
      ChatMessageEntry(id: 5, sender: admin, created: DateTime.now().toUtc(), text: '', attachments: [plan]),
    );
    await tester.pumpAndSettle();
    verify(() => chat.send(summary.id, '', [plan.id])).called(1);
    expect(draft.readyIds, [other.id]);
  });

  testWidgets('keeps the message and attachments until a full-storage retry completes', (tester) async {
    final chat = stubChat();
    final uploads = _MockUploads();
    final bytes = Uint8List(5);
    final local = LocalFile(name: 'note.txt', size: bytes.length, readRange: (_, _) async => bytes);
    final note = testEntry(local.name, id: 'note-id');
    final folder = Completer<ItemEntry>();
    final retry = Completer<ItemEntry>();
    final sending = Completer<ChatMessageEntry>();
    when(() => chat.folder(summary.id)).thenAnswer((_) => folder.future);
    when(() => uploads.start(root.id, local, ConflictPolicy.rename)).thenAnswer((_) async => 'session');
    Future<void> append() => uploads.append(
      'session',
      0,
      bytes,
      cancelToken: any(named: 'cancelToken'),
      onProgress: any(named: 'onProgress'),
    );
    when(append).thenAnswer((_) async {});
    when(
      () => uploads.complete('session', ConflictPolicy.rename),
    ).thenThrow(testProblem('complete', status: 507, codes: [ApiProblem.storageFullCode]));
    when(() => uploads.offset('session')).thenAnswer((_) async => bytes.length);
    when(() => chat.send(summary.id, 'See both', [plan.id, note.id])).thenAnswer((_) => sending.future);
    final container = await pumpRoutedApp(
      tester,
      location: '/spaces/space-id/chat',
      size: const Size(390, 844),
      overrides: [
        ...serviceOverrides(
          auth: MockAuthService(),
          chat: chat,
          spaces: stubSpaces(spaces: [family()]),
        ),
        uploadsServiceProvider.overrideWithValue(uploads),
      ],
    );
    final drafts = chatDraftProvider(summary.id);
    final draft = container.read(drafts.notifier)..addExisting([plan, plan]);
    final send = find.widgetWithIcon(IconButton, FluentIcons.send_24_regular);
    final input = find.descendant(of: find.byType(ChatComposer), matching: find.byType(TextField));
    await tester.enterText(input, 'See both');
    final upload = draft.upload([local, local]);
    await tester.pump();
    expect(tester.widget<IconButton>(send).onPressed, isNull);
    await tester.sendKeyEvent(LogicalKeyboardKey.enter);
    verifyNever(() => chat.send(any(), any(), any()));
    draft.remove(container.read(drafts).last);
    folder.complete(root);
    await upload;
    await tester.pumpAndSettle();
    expect(container.read(drafts).last.status, ChatAttachmentStatus.failed);
    expect(tester.widget<IconButton>(send).onPressed, isNull);
    await tester.sendKeyEvent(LogicalKeyboardKey.enter);
    verifyNever(() => chat.send(any(), any(), any()));

    when(() => uploads.complete('session', ConflictPolicy.rename)).thenAnswer((_) => retry.future);
    await tester.tap(find.byIcon(FluentIcons.arrow_clockwise_24_regular));
    await tester.pump();
    expect(container.read(drafts).last.status, ChatAttachmentStatus.uploading);
    expect(tester.widget<IconButton>(send).onPressed, isNull);
    retry.complete(note);
    await tester.pumpAndSettle();

    verify(() => uploads.start(root.id, local, ConflictPolicy.rename)).called(1);
    verify(append).called(1);
    verify(() => uploads.offset('session')).called(1);
    expect(draft.readyIds, [plan.id, note.id]);
    await tester.tap(send);
    await tester.pump();
    expect(tester.widget<TextField>(input).readOnly, isTrue);
    expect(tester.widget<IconButton>(find.widgetWithIcon(IconButton, FluentIcons.attach_24_regular)).onPressed, isNull);
    sending.complete(
      ChatMessageEntry(
        id: 2,
        sender: admin,
        created: DateTime.now().toUtc(),
        text: 'See both',
        attachments: [plan, note],
      ),
    );
    await tester.pumpAndSettle();
    verify(() => chat.send(summary.id, 'See both', [plan.id, note.id])).called(1);
    expect(container.read(drafts), isEmpty);
    expect(find.byType(ChatMessageTile), findsOneWidget);
  });

  testWidgets('groups the media of a message and aligns the own messages at the end', (tester) async {
    final photos = [
      for (var index = 0; index < 5; index++)
        testEntry('photo$index.jpg', id: 'photo-$index', type: ItemType.image, hasPreview: true),
    ];
    final chat = stubChat(
      messages: [
        ChatMessageEntry(
          id: 3,
          sender: admin,
          created: DateTime.now().toUtc(),
          text: 'Holiday',
          attachments: [...photos, plan],
        ),
        hello,
      ],
    );
    await pumpChat(tester, chat);

    expect(find.byType(ChatMediaGrid), findsOneWidget);
    expect(find.text('+1'), findsOneWidget);
    expect(find.text('plan.pdf'), findsNWidgets(2));
    expect(find.text('Today'), findsOneWidget);
    final own = tester.getRect(find.text('Holiday'));
    final other = tester.getRect(find.text('Hello family'));
    expect(own.right, greaterThan(other.right));
    expect(find.byType(ChatMessageTile), findsNWidgets(2));
  });

  testWidgets('deletes a message after the confirmation', (tester) async {
    final chat = stubChat(messages: [hello]);
    when(() => chat.delete('space-id', 1)).thenAnswer((_) async {});
    await pumpChat(tester, chat);

    await tester.longPress(find.text('Hello family'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Delete message').last);
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Delete message'));
    await tester.pumpAndSettle();

    expect(find.text('Hello family'), findsNothing);
    verify(() => chat.delete('space-id', 1)).called(1);
  });

  testWidgets('shows who is typing and the messages of other members', (tester) async {
    final chat = stubChat();
    final realtime = await pumpChat(tester, chat);
    expect(find.text('No messages yet'), findsOneWidget);

    realtime.emit(const ChatTyping('space-id', bob));
    await tester.pump();
    await tester.pump();
    expect(find.text('Bob Jones is typing…'), findsOneWidget);

    when(() => chat.page('space-id', before: any(named: 'before'))).thenAnswer((_) async => [hello]);
    realtime.emit(const ChatChanged('space-id', {}));
    await tester.pump(const Duration(seconds: 6));
    await tester.pumpAndSettle();

    expect(find.text('Hello family'), findsOneWidget);
    expect(find.text('Bob Jones is typing…'), findsNothing);
    verify(() => chat.markRead('space-id')).called(2);
  });

  testWidgets('opens the chat panel from a space folder in landscape', (tester) async {
    final chat = stubChat(messages: [hello]);
    await pumpChat(tester, chat, location: '/folders/space-root', unread: 3);

    expect(find.text('3'), findsWidgets);
    await tester.tap(find.byIcon(FluentIcons.chat_24_regular).first);
    await tester.pumpAndSettle();

    expect(find.byType(SpaceChatView), findsOneWidget);
    expect(find.text('Hello family'), findsOneWidget);
    verify(() => chat.markRead('space-id')).called(1);
  });

  testWidgets('opens the chat page from a space folder in portrait', (tester) async {
    final chat = stubChat(messages: [hello]);
    await pumpChat(tester, chat, location: '/folders/space-root', size: const Size(390, 844));
    expect(find.byType(FloatingActionButton), findsOneWidget);

    await tester.tap(find.byIcon(FluentIcons.chat_24_regular).first);
    await tester.pumpAndSettle();

    expect(find.text('Family · Chat'), findsOneWidget);
    expect(find.text('Hello family'), findsOneWidget);
    expect(find.byType(FloatingActionButton), findsNothing);

    await tester.tap(find.byIcon(FluentIcons.folder_open_24_regular));
    await tester.pumpAndSettle();
    expect(find.byType(FloatingActionButton), findsOneWidget);
  });
}

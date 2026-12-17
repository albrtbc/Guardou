import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:guardou/api/generated/models/chat_message_entry.dart';
import 'package:guardou/api/generated/models/item_kind.dart';
import 'package:guardou/api/generated/models/item_type.dart';
import 'package:guardou/api/generated/models/preview_size.dart';
import 'package:guardou/api/generated/models/space_entry.dart';
import 'package:guardou/api/generated/models/space_summary.dart';
import 'package:guardou/api/generated/models/user_summary.dart';
import 'package:guardou/core/realtime/realtime_event.dart';
import 'package:guardou/features/chat/chat_composer.dart';
import 'package:guardou/features/chat/chat_media_grid.dart';
import 'package:guardou/features/chat/chat_message_tile.dart';
import 'package:guardou/features/chat/space_chat_view.dart';
import 'package:mocktail/mocktail.dart';

import '../../helpers/test_app.dart';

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
      await tester.tap(find.byIcon(FluentIcons.send_24_regular));
      await tester.pumpAndSettle();

      expect(find.text('Hi Bob'), findsOneWidget);
      verify(() => chat.typing('space-id')).called(1);
    });
  }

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

    await tester.tap(find.byIcon(FluentIcons.chat_24_regular).first);
    await tester.pumpAndSettle();

    expect(find.text('Family · Chat'), findsOneWidget);
    expect(find.text('Hello family'), findsOneWidget);
  });
}

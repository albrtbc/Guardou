import 'dart:async';

import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/api/generated/models/item_details.dart';
import 'package:guardou/api/generated/models/item_kind.dart';
import 'package:guardou/api/generated/models/new_space_request.dart';
import 'package:guardou/api/generated/models/space_entry.dart';
import 'package:guardou/api/generated/models/space_request.dart';
import 'package:guardou/api/generated/models/space_summary.dart';
import 'package:guardou/api/generated/models/trash_entry.dart';
import 'package:guardou/api/generated/models/user_summary.dart';
import 'package:guardou/app/router/routes.dart';
import 'package:guardou/core/api/api_problem.dart';
import 'package:guardou/core/widgets/navigation_list.dart';
import 'package:mocktail/mocktail.dart';

import '../../helpers/test_app.dart';

void main() {
  const owner = UserSummary(
    id: 'admin-id',
    username: 'admin',
    displayName: 'Admin User',
    email: 'admin@example.com',
    hasPicture: false,
  );
  const bob = UserSummary(
    id: 'bob-id',
    username: 'bob',
    displayName: 'Bob Jones',
    email: 'bob@example.com',
    hasPicture: false,
  );
  const familySummary = SpaceSummary(id: 'space-id', name: 'Family', icon: 'home', color: 'green', encrypted: false);
  final familyRoot = testEntry(
    'Family',
    id: 'space-root',
    parentId: null,
    kind: ItemKind.folder,
    canModify: false,
    space: familySummary,
  );
  final family = SpaceEntry(
    id: 'space-id',
    name: 'Family',
    icon: 'home',
    color: 'green',
    encrypted: false,
    locked: false,
    root: familyRoot,
    owner: owner,
    members: const [bob],
    canManage: true,
    trashedItems: 0,
    unreadMessages: 0,
  );

  setUpAll(() {
    registerFallbackValue(const SpaceRequest(name: '', icon: '', color: ''));
    registerFallbackValue(const NewSpaceRequest(name: '', icon: '', color: '', passphrase: null));
  });

  Future<void> pumpSpaces(WidgetTester tester, MockSpacesService spaces, {Size size = const Size(1280, 800)}) =>
      pumpRoutedApp(
        tester,
        location: '/spaces',
        size: size,
        overrides: serviceOverrides(auth: MockAuthService(), spaces: spaces),
      );

  testWidgets('shows the spaces as folders with the space icon in landscape', (tester) async {
    await pumpSpaces(tester, stubSpaces(spaces: [family]));

    expect(find.text('Family'), findsNWidgets(2));
    expect(find.byIcon(FluentIcons.home_24_regular), findsNWidgets(2));
  });

  testWidgets('lists the spaces in the left panel and opens a space', (tester) async {
    final root = testEntry('', id: 'space-root', parentId: null, kind: ItemKind.folder, canModify: false);
    await pumpRoutedApp(
      tester,
      location: '/files',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        files: stubFiles(
          folders: {
            Routes.rootFolderId: testFolder(testRoot, const []),
            'space-root': testFolder(root, const [], space: familySummary),
          },
        ),
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    expect(find.text('New space'), findsOneWidget);
    await tester.tap(find.descendant(of: find.byType(NavigationList), matching: find.text('Family')));
    await tester.pumpAndSettle();

    expect(tester.widget<NavigationTile>(find.widgetWithText(NavigationTile, 'Family')).selected, isTrue);
    expect(tester.widget<NavigationTile>(find.widgetWithText(NavigationTile, 'Files')).selected, isFalse);
  });

  testWidgets('selects the space while its folder loads', (tester) async {
    final loading = Completer<ItemDetails>();
    final files = stubFiles();
    when(() => files.item('space-root')).thenAnswer((_) => loading.future);
    await pumpRoutedApp(
      tester,
      location: '/files',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        files: files,
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    await tester.tap(find.descendant(of: find.byType(NavigationList), matching: find.text('Family')));
    await tester.pump();

    expect(tester.widget<NavigationTile>(find.widgetWithText(NavigationTile, 'Family')).selected, isTrue);
    expect(tester.widget<NavigationTile>(find.widgetWithText(NavigationTile, 'Files')).selected, isFalse);
    loading.complete(testFolder(familyRoot, const [], space: familySummary));
    await tester.pumpAndSettle();
  });

  testWidgets('opens the spaces from the header of the left panel', (tester) async {
    await pumpRoutedApp(
      tester,
      location: '/files',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    await tester.tap(find.descendant(of: find.byType(NavigationList), matching: find.text('Spaces')));
    await tester.pumpAndSettle();

    expect(find.widgetWithText(TextButton, 'New space'), findsNWidgets(2));
    expect(find.text('Family'), findsNWidgets(2));
  });

  testWidgets('lists the spaces of the user in portrait', (tester) async {
    await pumpSpaces(tester, stubSpaces(spaces: [family]), size: const Size(400, 800));

    expect(find.text('Family'), findsOneWidget);
    expect(find.text('Spaces'), findsWidgets);
  });

  testWidgets('shows an empty state', (tester) async {
    await pumpSpaces(tester, stubSpaces());

    expect(find.text('No spaces'), findsOneWidget);
  });

  testWidgets('creates a space with a name and an icon', (tester) async {
    final spaces = stubSpaces();
    when(() => spaces.create(any())).thenAnswer((_) async => family);
    await pumpSpaces(tester, spaces);

    await tester.tap(find.text('New space').first);
    await tester.pumpAndSettle();
    await tester.enterText(find.descendant(of: find.byType(AlertDialog), matching: find.byType(TextField)), 'Family');
    await tester.tap(find.byKey(const ValueKey('space-color-green')));
    await tester.tap(find.byKey(const ValueKey('space-icon-home')));
    await tester.tap(find.widgetWithText(FilledButton, 'Create'));
    await tester.pumpAndSettle();

    verify(
      () => spaces.create(const NewSpaceRequest(name: 'Family', icon: 'home', color: 'green', passphrase: null)),
    ).called(1);
    expect(find.text('Space Family created'), findsOneWidget);
  });

  testWidgets('creates an encrypted space with a confirmed passphrase', (tester) async {
    final spaces = stubSpaces();
    when(() => spaces.create(any())).thenAnswer((_) async => family);
    await pumpSpaces(tester, spaces);

    await tester.tap(find.text('New space').first);
    await tester.pumpAndSettle();
    await tester.enterText(
      find.descendant(of: find.byType(AlertDialog), matching: find.byType(TextField)).first,
      'Vault',
    );
    final encrypt = find.descendant(of: find.byKey(const ValueKey('space-encrypted')), matching: find.byType(Switch));
    await tester.ensureVisible(encrypt);
    await tester.tap(encrypt);
    await tester.pumpAndSettle();
    await tester.enterText(
      find.descendant(of: find.byKey(const ValueKey('space-passphrase')), matching: find.byType(TextField)),
      'correct horse',
    );
    await tester.enterText(
      find.descendant(
        of: find.byKey(const ValueKey('space-passphrase-confirmation')),
        matching: find.byType(TextField),
      ),
      'other horse',
    );
    await tester.tap(find.widgetWithText(FilledButton, 'Create'));
    await tester.pumpAndSettle();

    expect(find.text('The passphrases are not the same.'), findsOneWidget);
    verifyNever(() => spaces.create(any()));

    await tester.enterText(
      find.descendant(
        of: find.byKey(const ValueKey('space-passphrase-confirmation')),
        matching: find.byType(TextField),
      ),
      'correct horse',
    );
    await tester.tap(find.widgetWithText(FilledButton, 'Create'));
    await tester.pumpAndSettle();

    verify(
      () => spaces.create(
        const NewSpaceRequest(name: 'Vault', icon: 'folder', color: 'blue', passphrase: 'correct horse'),
      ),
    ).called(1);
  });

  for (final (orientation, size) in [('landscape', const Size(1280, 800)), ('portrait', const Size(400, 800))]) {
    testWidgets('unlocks a locked space from its folder in $orientation', (tester) async {
      final files = stubFiles(folders: {Routes.rootFolderId: testFolder(testRoot, const [])});
      final spaces = stubSpaces(spaces: [family.copyWith(encrypted: true, locked: true)]);
      var locked = true;
      when(() => files.item('space-root')).thenAnswer(
        (_) async => locked
            ? throw testProblem('space-root', status: 423, codes: [ApiProblem.spaceLockedCode], spaceId: 'space-id')
            : testFolder(familyRoot, const [], space: familySummary),
      );
      when(() => spaces.unlock('space-id', any())).thenAnswer((invocation) async {
        if (invocation.positionalArguments[1] != 'correct horse') {
          throw testProblem('unlock', status: 400, codes: [ApiProblem.wrongPassphraseCode]);
        }
        locked = false;
      });
      await pumpRoutedApp(
        tester,
        location: Routes.folder('space-root'),
        size: size,
        overrides: serviceOverrides(auth: MockAuthService(), files: files, spaces: spaces),
      );

      expect(find.text('This space is locked'), findsOneWidget);
      await tester.tap(find.widgetWithText(FilledButton, 'Unlock'));
      await tester.pumpAndSettle();
      await tester.enterText(find.descendant(of: find.byType(AlertDialog), matching: find.byType(TextField)), 'wrong');
      await tester.tap(
        find.descendant(of: find.byType(AlertDialog), matching: find.widgetWithText(FilledButton, 'Unlock')),
      );
      await tester.pumpAndSettle();

      expect(find.text('The passphrase is not correct.'), findsOneWidget);

      await tester.enterText(
        find.descendant(of: find.byType(AlertDialog), matching: find.byType(TextField)),
        'correct horse',
      );
      await tester.tap(
        find.descendant(of: find.byType(AlertDialog), matching: find.widgetWithText(FilledButton, 'Unlock')),
      );
      await tester.pumpAndSettle();

      expect(find.byType(AlertDialog), findsNothing);
      expect(find.text('This space is locked'), findsNothing);
    });
  }

  testWidgets('gives the encryption actions of an encrypted space', (tester) async {
    final spaces = stubSpaces(spaces: [family.copyWith(encrypted: true, locked: false)]);
    when(() => spaces.lock('space-id')).thenAnswer((_) async {});
    await pumpSpaces(tester, spaces);

    expect(find.byIcon(FluentIcons.lock_open_16_regular), findsOneWidget);
    await tester.tap(find.text('Family').last, buttons: kSecondaryButton);
    await tester.pumpAndSettle();

    expect(find.text('Change passphrase'), findsOneWidget);
    await tester.tap(find.text('Lock'));
    await tester.pumpAndSettle();

    verify(() => spaces.lock('space-id')).called(1);
  });

  testWidgets('refuses an empty name', (tester) async {
    await pumpSpaces(tester, stubSpaces());

    await tester.tap(find.text('New space').first);
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Create'));
    await tester.pumpAndSettle();

    expect(find.text('Enter a name with 1 to 100 characters.'), findsOneWidget);
  });

  testWidgets('deletes a space after a confirmation', (tester) async {
    final spaces = stubSpaces(spaces: [family]);
    when(() => spaces.delete('space-id')).thenAnswer((_) async {});
    await pumpSpaces(tester, spaces);

    await tester.tap(find.text('Family').last, buttons: kSecondaryButton);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Delete space'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Delete space'));
    await tester.pumpAndSettle();

    verify(() => spaces.delete('space-id')).called(1);
    expect(find.text('Space deleted'), findsOneWidget);
  });

  testWidgets('shows the space name in the breadcrumbs of a space folder', (tester) async {
    final root = testEntry('', id: 'space-root', parentId: null, kind: ItemKind.folder, canModify: false);
    final photos = testEntry('photos', id: 'photos', parentId: 'space-root', kind: ItemKind.folder);
    final files = stubFiles(
      folders: {
        'photos': testFolder(
          photos,
          const [],
          ancestors: [testRootCrumb.copyWith(id: 'space-root')],
          space: familySummary,
        ),
        'space-root': testFolder(root, [photos], space: familySummary),
      },
    );
    await pumpRoutedApp(
      tester,
      location: '/folders/photos',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        files: files,
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    expect(find.text('Spaces'), findsWidgets);
    expect(find.text('Family'), findsWidgets);
    expect(find.text('My files'), findsNothing);
  });

  testWidgets('manages the space from the folder header', (tester) async {
    final spaces = stubSpaces(spaces: [family]);
    when(() => spaces.update('space-id', any())).thenAnswer((_) async => family);
    await pumpRoutedApp(
      tester,
      location: '/folders/space-root',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        files: stubFiles(folders: {'space-root': testFolder(familyRoot, const [], space: familySummary)}),
        spaces: spaces,
      ),
    );

    await tester.tap(find.byTooltip('Manage space'));
    await tester.pumpAndSettle();
    expect(find.text('Share'), findsOneWidget);
    await tester.tap(find.text('Space settings'));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('space-color-red')));
    await tester.tap(find.widgetWithText(FilledButton, 'Save'));
    await tester.pumpAndSettle();

    verify(() => spaces.update('space-id', const SpaceRequest(name: 'Family', icon: 'home', color: 'red'))).called(1);
  });

  testWidgets('opens the space menu from the left panel', (tester) async {
    await pumpRoutedApp(
      tester,
      location: '/files',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    await tester.tap(
      find.descendant(of: find.byType(NavigationList), matching: find.text('Family')),
      buttons: kSecondaryButton,
    );
    await tester.pumpAndSettle();

    expect(find.text('Space settings'), findsOneWidget);
    expect(find.text('Delete space'), findsOneWidget);
  });

  testWidgets('gives members the member actions', (tester) async {
    await pumpSpaces(
      tester,
      stubSpaces(
        spaces: [
          family.copyWith(owner: bob, members: const [owner], canManage: false),
        ],
      ),
    );

    await tester.tap(find.text('Family').last, buttons: kSecondaryButton);
    await tester.pumpAndSettle();

    expect(find.text('Members'), findsOneWidget);
    expect(find.text('Leave space'), findsOneWidget);
    expect(find.text('Space settings'), findsNothing);
  });

  testWidgets('collapses the spaces in the left panel', (tester) async {
    await pumpRoutedApp(
      tester,
      location: '/files',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        spaces: stubSpaces(spaces: [family]),
      ),
    );
    final drawerFamily = find.descendant(of: find.byType(NavigationList), matching: find.text('Family'));
    expect(drawerFamily, findsOneWidget);

    await tester.tap(find.byTooltip('Collapse'));
    await tester.pumpAndSettle();

    expect(drawerFamily, findsNothing);
    expect(find.byTooltip('Expand'), findsOneWidget);
  });

  testWidgets('shows the spaces with trashed items in the main trash', (tester) async {
    final trash = MockTrashService();
    when(() => trash.list(spaceId: any(named: 'spaceId'))).thenAnswer((_) async => []);
    await pumpRoutedApp(
      tester,
      location: '/trash',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        trash: trash,
        spaces: stubSpaces(spaces: [family.copyWith(trashedItems: 3)]),
      ),
    );

    expect(find.text('Also in the trash of your spaces'), findsOneWidget);
    await tester.tap(find.text('Family · 3'));
    await tester.pumpAndSettle();

    expect(find.text('Trash of Family'), findsOneWidget);
  });

  testWidgets('opens the trash of a space', (tester) async {
    final trash = MockTrashService();
    when(() => trash.list(spaceId: 'space-id')).thenAnswer(
      (_) async => [
        TrashEntry(entry: testEntry('old.txt'), trashed: DateTime.utc(2026), expires: DateTime.utc(2026, 2)),
      ],
    );
    await pumpRoutedApp(
      tester,
      location: '/spaces/space-id/trash',
      overrides: serviceOverrides(
        auth: MockAuthService(),
        trash: trash,
        spaces: stubSpaces(spaces: [family]),
      ),
    );

    expect(find.text('Trash of Family'), findsOneWidget);
    expect(find.text('old.txt'), findsOneWidget);
  });
}

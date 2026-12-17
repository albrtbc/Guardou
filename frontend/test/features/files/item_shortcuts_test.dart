import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/api/generated/models/breadcrumb.dart';
import 'package:guardou/api/generated/models/conflict_policy.dart';
import 'package:guardou/api/generated/models/item_kind.dart';
import 'package:guardou/api/generated/models/preview_size.dart';
import 'package:guardou/app/router/app_router.dart';
import 'package:guardou/core/widgets/focus_outline.dart';
import 'package:guardou/features/files/file_grid_view.dart';
import 'package:guardou/features/files/file_list_view.dart';
import 'package:guardou/features/search/search_panel.dart';
import 'package:guardou/features/shortcuts/shortcuts_dialog.dart';
import 'package:mocktail/mocktail.dart';

import '../../helpers/test_app.dart';

void main() {
  const docsCrumb = Breadcrumb(id: 'docs', name: 'docs');

  final docs = testEntry('docs', kind: ItemKind.folder);
  final reports = testEntry('reports', parentId: 'docs', kind: ItemKind.folder);
  final small = testEntry('small.txt', parentId: 'docs', size: 10);
  final big = testEntry('big.txt', parentId: 'docs', size: 5000);

  final folders = {
    'root': testFolder(testRoot, [docs]),
    testRootId: testFolder(testRoot, [docs]),
    'docs': testFolder(docs, [reports, small, big], ancestors: [testRootCrumb]),
    'reports': testFolder(reports, const [], ancestors: [testRootCrumb, docsCrumb]),
  };

  late MockFilesService files;
  late MockBrowserFiles browser;

  setUpAll(() {
    registerFallbackValue(PreviewSize.thumbnail);
    registerFallbackValue(CancelToken());
    registerFallbackValue(ConflictPolicy.fail);
    registerFallbackValue(Uri());
  });

  setUp(() {
    files = stubFiles(folders: folders);
    browser = stubBrowser();
  });

  Future<ProviderContainer> pumpFolder(WidgetTester tester, String location, {Size size = const Size(1280, 800)}) =>
      pumpRoutedApp(
        tester,
        location: location,
        size: size,
        overrides: serviceOverrides(auth: MockAuthService(), files: files, browser: browser),
      );

  String path(ProviderContainer container) => container.read(appRouterProvider).state.uri.path;

  Future<void> press(WidgetTester tester, LogicalKeyboardKey key, {bool control = false, bool shift = false}) async {
    if (control) {
      await tester.sendKeyDownEvent(LogicalKeyboardKey.controlLeft);
    }
    if (shift) {
      await tester.sendKeyDownEvent(LogicalKeyboardKey.shiftLeft);
    }
    await tester.sendKeyEvent(key);
    if (shift) {
      await tester.sendKeyUpEvent(LogicalKeyboardKey.shiftLeft);
    }
    if (control) {
      await tester.sendKeyUpEvent(LogicalKeyboardKey.controlLeft);
    }
    await tester.pumpAndSettle();
  }

  testWidgets('moves the selection with the arrow keys and opens with Enter', (tester) async {
    final container = await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.arrowDown);
    expect(find.text('1 selected'), findsOneWidget);
    await press(tester, LogicalKeyboardKey.arrowDown);
    await press(tester, LogicalKeyboardKey.arrowUp);
    await press(tester, LogicalKeyboardKey.enter);

    expect(path(container), '/folders/reports');
  });

  testWidgets('shows a visible focus on the keyboard item', (tester) async {
    await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.arrowDown);

    final outlines = tester.widgetList<FocusOutline>(find.byType(FocusOutline)).where((outline) => outline.visible);
    expect(outlines, hasLength(1));
  });

  testWidgets('extends the selection with Shift and goes to the edges', (tester) async {
    final container = await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.arrowDown);
    await press(tester, LogicalKeyboardKey.arrowDown, shift: true);
    await press(tester, LogicalKeyboardKey.arrowDown, shift: true);
    expect(find.text('3 selected'), findsOneWidget);

    await press(tester, LogicalKeyboardKey.home);
    expect(find.text('1 selected'), findsOneWidget);
    await press(tester, LogicalKeyboardKey.end, shift: true);
    expect(find.text('3 selected'), findsOneWidget);

    await press(tester, LogicalKeyboardKey.escape);
    expect(find.textContaining('selected'), findsNothing);
    expect(path(container), '/folders/docs');
  });

  testWidgets('moves through the grid in two dimensions', (tester) async {
    final container = await pumpFolder(tester, '/folders/docs');
    await press(tester, LogicalKeyboardKey.keyL, control: true, shift: true);
    expect(find.byType(FileGridView), findsOneWidget);

    await press(tester, LogicalKeyboardKey.arrowDown);
    await press(tester, LogicalKeyboardKey.arrowDown);
    await press(tester, LogicalKeyboardKey.arrowRight);
    await press(tester, LogicalKeyboardKey.enter);

    expect(path(container), '/view/small.txt');
  });

  testWidgets('switches between list and grid', (tester) async {
    await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.keyL, control: true, shift: true);
    expect(find.byType(FileGridView), findsOneWidget);
    await press(tester, LogicalKeyboardKey.keyL, control: true, shift: true);
    expect(find.byType(FileListView), findsOneWidget);
  });

  testWidgets('opens the parent folder with Backspace and Alt+Up', (tester) async {
    final container = await pumpFolder(tester, '/folders/reports');

    await press(tester, LogicalKeyboardKey.backspace);
    expect(path(container), '/folders/docs');

    await tester.sendKeyDownEvent(LogicalKeyboardKey.altLeft);
    await tester.sendKeyEvent(LogicalKeyboardKey.arrowUp);
    await tester.sendKeyUpEvent(LogicalKeyboardKey.altLeft);
    await tester.pumpAndSettle();
    expect(path(container), '/files');
  });

  testWidgets('renames with F2 and moves to the trash with Delete', (tester) async {
    when(() => files.trash(['big.txt'])).thenAnswer((_) async {});
    await pumpFolder(tester, '/folders/docs');

    await tester.tap(find.text('big.txt'));
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.f2);
    expect(find.byType(AlertDialog), findsOneWidget);
    await press(tester, LogicalKeyboardKey.escape);

    await press(tester, LogicalKeyboardKey.delete);
    verify(() => files.trash(['big.txt'])).called(1);
  });

  testWidgets('copies and pastes items into another folder', (tester) async {
    when(() => files.copy(any(), any(), any())).thenAnswer((_) async => testEntry('small.txt', parentId: 'reports'));
    final container = await pumpFolder(tester, '/folders/docs');

    await tester.tap(find.text('small.txt'));
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.keyC, control: true);
    expect(find.text('1 item copied. Paste it into a folder.'), findsOneWidget);

    container.read(appRouterProvider).go('/folders/reports');
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.keyV, control: true);

    verify(() => files.copy('small.txt', 'reports', ConflictPolicy.fail)).called(1);
  });

  testWidgets('cuts and pastes items into another folder', (tester) async {
    when(() => files.move(any(), any(), any())).thenAnswer((_) async => testEntry('big.txt', parentId: 'reports'));
    final container = await pumpFolder(tester, '/folders/docs');

    await tester.tap(find.text('big.txt'));
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.keyX, control: true);
    final cut = tester.widget<Opacity>(find.ancestor(of: find.text('big.txt'), matching: find.byType(Opacity)).first);
    expect(cut.opacity, lessThan(1));

    await press(tester, LogicalKeyboardKey.keyV, control: true);
    verifyNever(() => files.move(any(), any(), any()));

    container.read(appRouterProvider).go('/folders/reports');
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.keyV, control: true);

    verify(() => files.move('big.txt', 'reports', ConflictPolicy.fail)).called(1);
  });

  testWidgets('downloads the selection with Ctrl+S', (tester) async {
    when(() => files.downloadUri(any())).thenReturn(Uri.parse('https://guardou.test/download'));
    await pumpFolder(tester, '/folders/docs');

    await tester.tap(find.text('big.txt'));
    await tester.pumpAndSettle();
    await press(tester, LogicalKeyboardKey.keyS, control: true);

    verify(() => browser.download(Uri.parse('https://guardou.test/download'))).called(1);
  });

  testWidgets('opens the actions menu with Shift+F10', (tester) async {
    await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.arrowDown);
    await press(tester, LogicalKeyboardKey.f10, shift: true);

    expect(find.text('Move to trash'), findsOneWidget);
  });

  testWidgets('opens the search with a slash', (tester) async {
    await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.slash);

    expect(find.byType(SearchPanel), findsOneWidget);
  });

  testWidgets('opens the settings with Ctrl+comma', (tester) async {
    final container = await pumpFolder(tester, '/folders/docs');

    await press(tester, LogicalKeyboardKey.comma, control: true);

    expect(path(container), '/settings');
  });

  for (final size in [const Size(1280, 800), const Size(390, 844)]) {
    testWidgets('shows the shortcut help with F1 at $size', (tester) async {
      await pumpFolder(tester, '/folders/docs', size: size);

      await press(tester, LogicalKeyboardKey.f1);

      expect(find.byType(ShortcutsDialog), findsOneWidget);
      expect(find.text('Keyboard shortcuts'), findsNWidgets(2));
      expect(find.text('Go to the parent folder'), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  }
}

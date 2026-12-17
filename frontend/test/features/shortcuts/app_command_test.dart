import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/features/shortcuts/app_command.dart';
import 'package:guardou/features/shortcuts/shortcuts_dialog.dart';
import 'package:guardou/l10n/generated/app_localizations_en.dart';

void main() {
  final l10n = AppLocalizationsEn();

  test('uses Ctrl on Windows and Linux and Cmd on macOS', () {
    expect(ShortcutLabel.keysOf(AppCommand.copy.activators.single, l10n), ['Ctrl', 'C']);

    debugDefaultTargetPlatformOverride = TargetPlatform.macOS;
    addTearDown(() => debugDefaultTargetPlatformOverride = null);
    expect(ShortcutLabel.keysOf(AppCommand.copy.activators.single, l10n), ['Cmd', 'C']);
    debugDefaultTargetPlatformOverride = null;
  });

  test('names the keys of each command', () {
    expect(ShortcutLabel.keysOf(AppCommand.extendDown.activators.single, l10n), ['Shift', '↓']);
    expect(
      [for (final activator in AppCommand.parent.activators) ShortcutLabel.keysOf(activator, l10n)],
      [
        ['Backspace'],
        ['Alt', '↑'],
      ],
    );
    expect(ShortcutLabel.keysOf(AppCommand.search.activators.first, l10n), ['/']);
    expect(ShortcutLabel.keysOf(AppCommand.toggleLayout.activators.single, l10n), ['Ctrl', 'Shift', 'L']);
  });

  Future<void> pumpScopes(WidgetTester tester, List<String> calls, {VoidCallback? inner}) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: CommandShortcuts(
            handlers: {
              AppCommand.help: () => calls.add('outer help'),
              AppCommand.trash: () => calls.add('outer trash'),
            },
            child: CommandShortcuts(
              handlers: {AppCommand.trash: inner},
              child: const Column(
                children: [
                  Focus(autofocus: true, child: SizedBox.square(dimension: 10)),
                  TextField(),
                ],
              ),
            ),
          ),
        ),
      ),
    );
    await tester.pump();
  }

  testWidgets('gives the commands without an inner handler to the outer scope', (tester) async {
    final calls = <String>[];
    await pumpScopes(tester, calls, inner: () => calls.add('inner trash'));

    await tester.sendKeyEvent(LogicalKeyboardKey.f1);
    await tester.sendKeyEvent(LogicalKeyboardKey.delete);

    expect(calls, ['outer help', 'inner trash']);
  });

  testWidgets('gives a disabled inner command to the outer scope', (tester) async {
    final calls = <String>[];
    await pumpScopes(tester, calls);

    await tester.sendKeyEvent(LogicalKeyboardKey.delete);

    expect(calls, ['outer trash']);
  });

  testWidgets('ignores the commands while the user types', (tester) async {
    final calls = <String>[];
    await pumpScopes(tester, calls);
    await tester.tap(find.byType(TextField));
    await tester.pump();

    await tester.sendKeyEvent(LogicalKeyboardKey.f1);

    expect(calls, isEmpty);
  });
}

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../../l10n/generated/app_localizations.dart';
import 'app_command.dart';

Future<void> showShortcutsDialog(BuildContext context) =>
    showDialog<void>(context: context, builder: (_) => const ShortcutsDialog());

typedef _Entry = ({String label, List<AppCommand> commands});

class ShortcutsDialog extends StatelessWidget {
  const ShortcutsDialog({super.key});

  static const _maxWidth = 560.0;

  static List<(String, List<_Entry>)> _groups(AppLocalizations l10n) => [
    (
      l10n.shortcutsGeneral,
      [
        (label: l10n.search, commands: [AppCommand.search]),
        (label: l10n.shortcutSettings, commands: [AppCommand.settings]),
        (label: l10n.shortcutsTitle, commands: [AppCommand.help]),
      ],
    ),
    (
      l10n.shortcutsNavigation,
      [
        (
          label: l10n.shortcutMoveFocus,
          commands: [AppCommand.focusUp, AppCommand.focusDown, AppCommand.focusLeft, AppCommand.focusRight],
        ),
        (
          label: l10n.shortcutExtendSelection,
          commands: [AppCommand.extendUp, AppCommand.extendDown, AppCommand.extendLeft, AppCommand.extendRight],
        ),
        (label: l10n.shortcutFirstLast, commands: [AppCommand.focusFirst, AppCommand.focusLast]),
        (label: l10n.actionOpen, commands: [AppCommand.open]),
        (label: l10n.shortcutParent, commands: [AppCommand.parent]),
        (label: l10n.shortcutSelectAll, commands: [AppCommand.selectAll]),
        (label: l10n.clearSelection, commands: [AppCommand.clearSelection]),
        (label: l10n.shortcutToggleLayout, commands: [AppCommand.toggleLayout]),
      ],
    ),
    (
      l10n.shortcutsItems,
      [
        (label: l10n.moreActions, commands: [AppCommand.showActions]),
        (label: l10n.actionRename, commands: [AppCommand.rename]),
        (label: l10n.actionTrash, commands: [AppCommand.trash]),
        (label: l10n.shortcutCopy, commands: [AppCommand.copy]),
        (label: l10n.shortcutCut, commands: [AppCommand.cut]),
        (label: l10n.shortcutPaste, commands: [AppCommand.paste]),
        (label: l10n.actionDownload, commands: [AppCommand.download]),
      ],
    ),
    (
      l10n.shortcutsViewer,
      [
        (label: l10n.viewerPrevious, commands: [AppCommand.previous]),
        (label: l10n.viewerNext, commands: [AppCommand.next]),
        (label: l10n.close, commands: [AppCommand.close]),
      ],
    ),
  ];

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    return AlertDialog(
      title: Text(l10n.shortcutsTitle),
      scrollable: true,
      content: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: _maxWidth),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            for (final (title, entries) in _groups(l10n)) ...[
              Padding(
                padding: const EdgeInsets.only(top: 16, bottom: 8),
                child: Semantics(header: true, child: Text(title, style: textTheme.titleSmall)),
              ),
              for (final entry in entries) _ShortcutRow(label: entry.label, commands: entry.commands),
            ],
          ],
        ),
      ),
      actions: [TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.close))],
    );
  }
}

class _ShortcutRow extends StatelessWidget {
  const _ShortcutRow({required this.label, required this.commands});

  static const _gap = 4.0;

  final String label;
  final List<AppCommand> commands;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final activators = [for (final command in commands) ...command.activators];
    final keys = [for (final activator in activators) ShortcutLabel.keysOf(activator, l10n)];
    return MergeSemantics(
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: _gap),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(child: Text(label)),
            const SizedBox(width: 16),
            Flexible(
              child: Semantics(
                label: keys.map((parts) => parts.join(' ')).join(', '),
                child: ExcludeSemantics(
                  child: Wrap(
                    alignment: WrapAlignment.end,
                    spacing: _gap,
                    runSpacing: _gap,
                    children: [
                      for (final (index, parts) in keys.indexed) ...[
                        if (index > 0 && commands.length == 1) _Separator(l10n.shortcutsOr),
                        for (final part in parts) _KeyCap(part),
                      ],
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _Separator extends StatelessWidget {
  const _Separator(this.text);

  final String text;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 2),
    child: Text(text, style: Theme.of(context).textTheme.bodySmall),
  );
}

class _KeyCap extends StatelessWidget {
  const _KeyCap(this.text);

  final String text;

  @override
  Widget build(BuildContext context) {
    final colorScheme = Theme.of(context).colorScheme;
    return DecoratedBox(
      decoration: BoxDecoration(
        color: colorScheme.surfaceContainerHighest,
        border: Border.all(color: colorScheme.outlineVariant),
        borderRadius: BorderRadius.circular(6),
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
        child: Text(text, style: Theme.of(context).textTheme.labelMedium),
      ),
    );
  }
}

abstract final class ShortcutLabel {
  static List<String> keysOf(ShortcutActivator activator, AppLocalizations l10n) => switch (activator) {
    SingleActivator() => [
      if (activator.control) l10n.keyControl,
      if (activator.meta) l10n.keyMeta,
      if (activator.alt) l10n.keyAlt,
      if (activator.shift) l10n.keyShift,
      _keyName(activator.trigger, l10n),
    ],
    CharacterActivator(:final character) => [character],
    _ => const [],
  };

  static String _keyName(LogicalKeyboardKey key, AppLocalizations l10n) => switch (key) {
    LogicalKeyboardKey.arrowUp => '↑',
    LogicalKeyboardKey.arrowDown => '↓',
    LogicalKeyboardKey.arrowLeft => '←',
    LogicalKeyboardKey.arrowRight => '→',
    LogicalKeyboardKey.enter => l10n.keyEnter,
    LogicalKeyboardKey.delete => l10n.keyDelete,
    LogicalKeyboardKey.backspace => l10n.keyBackspace,
    LogicalKeyboardKey.home => l10n.keyHome,
    LogicalKeyboardKey.end => l10n.keyEnd,
    LogicalKeyboardKey.escape => l10n.keyEscape,
    LogicalKeyboardKey.contextMenu => l10n.keyContextMenu,
    _ => key.keyLabel,
  };
}

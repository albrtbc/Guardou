import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:flutter/widgets.dart';

enum AppCommand {
  focusUp,
  focusDown,
  focusLeft,
  focusRight,
  extendUp,
  extendDown,
  extendLeft,
  extendRight,
  focusFirst,
  focusLast,
  extendFirst,
  extendLast,
  open,
  parent,
  selectAll,
  clearSelection,
  showActions,
  rename,
  trash,
  copy,
  cut,
  paste,
  download,
  toggleLayout,
  search,
  settings,
  help,
  previous,
  next,
  close;

  List<ShortcutActivator> get activators => switch (this) {
    focusUp => const [SingleActivator(LogicalKeyboardKey.arrowUp)],
    focusDown => const [SingleActivator(LogicalKeyboardKey.arrowDown)],
    focusLeft || previous => const [SingleActivator(LogicalKeyboardKey.arrowLeft)],
    focusRight || next => const [SingleActivator(LogicalKeyboardKey.arrowRight)],
    extendUp => const [SingleActivator(LogicalKeyboardKey.arrowUp, shift: true)],
    extendDown => const [SingleActivator(LogicalKeyboardKey.arrowDown, shift: true)],
    extendLeft => const [SingleActivator(LogicalKeyboardKey.arrowLeft, shift: true)],
    extendRight => const [SingleActivator(LogicalKeyboardKey.arrowRight, shift: true)],
    focusFirst => const [SingleActivator(LogicalKeyboardKey.home)],
    focusLast => const [SingleActivator(LogicalKeyboardKey.end)],
    extendFirst => const [SingleActivator(LogicalKeyboardKey.home, shift: true)],
    extendLast => const [SingleActivator(LogicalKeyboardKey.end, shift: true)],
    open => const [SingleActivator(LogicalKeyboardKey.enter)],
    parent => const [
      SingleActivator(LogicalKeyboardKey.backspace),
      SingleActivator(LogicalKeyboardKey.arrowUp, alt: true),
    ],
    selectAll => [_primary(LogicalKeyboardKey.keyA)],
    clearSelection || close => const [SingleActivator(LogicalKeyboardKey.escape)],
    showActions => const [
      SingleActivator(LogicalKeyboardKey.f10, shift: true),
      SingleActivator(LogicalKeyboardKey.contextMenu),
    ],
    rename => const [SingleActivator(LogicalKeyboardKey.f2)],
    trash => const [SingleActivator(LogicalKeyboardKey.delete)],
    copy => [_primary(LogicalKeyboardKey.keyC)],
    cut => [_primary(LogicalKeyboardKey.keyX)],
    paste => [_primary(LogicalKeyboardKey.keyV)],
    download => [_primary(LogicalKeyboardKey.keyS)],
    toggleLayout => [_primary(LogicalKeyboardKey.keyL, shift: true)],
    search => [const CharacterActivator('/'), _primary(LogicalKeyboardKey.keyK)],
    settings => [_primary(LogicalKeyboardKey.comma)],
    help => const [SingleActivator(LogicalKeyboardKey.f1)],
  };

  static bool get usesMeta => switch (defaultTargetPlatform) {
    TargetPlatform.macOS || TargetPlatform.iOS => true,
    _ => false,
  };

  static SingleActivator _primary(LogicalKeyboardKey key, {bool shift = false}) =>
      SingleActivator(key, control: !usesMeta, meta: usesMeta, shift: shift);
}

class CommandIntent extends Intent {
  const CommandIntent(this.command);

  final AppCommand command;
}

class CommandShortcuts extends StatelessWidget {
  const CommandShortcuts({super.key, required this.handlers, required this.child});

  final Map<AppCommand, VoidCallback?> handlers;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Shortcuts(
      shortcuts: {
        for (final command in handlers.keys)
          for (final activator in command.activators) activator: CommandIntent(command),
      },
      child: Actions(actions: {CommandIntent: _CommandAction(handlers, context)}, child: child),
    );
  }
}

class _CommandAction extends Action<CommandIntent> {
  _CommandAction(this._handlers, this._outer);

  final Map<AppCommand, VoidCallback?> _handlers;
  final BuildContext _outer;

  Action<CommandIntent>? _parent(CommandIntent intent) => Actions.maybeFind<CommandIntent>(_outer, intent: intent);

  @override
  bool isEnabled(CommandIntent intent) => switch (_handlers[intent.command]) {
    _? => !_isTyping,
    null => _parent(intent)?.isEnabled(intent) ?? false,
  };

  @override
  void invoke(CommandIntent intent) => switch (_handlers[intent.command]) {
    final handler? => handler(),
    null => _parent(intent)?.invoke(intent),
  };

  static bool get _isTyping =>
      FocusManager.instance.primaryFocus?.context?.findAncestorWidgetOfExactType<EditableText>() != null;
}

import 'package:flutter/material.dart';

import '../../api/generated/models/item_entry.dart';
import '../../core/layout/window_size_class.dart';
import '../../l10n/generated/app_localizations.dart';
import 'item_action.dart';

Future<ItemAction?> showItemActions(
  BuildContext context, {
  required List<ItemEntry> entries,
  required Offset position,
  List<ItemAction> actions = ItemAction.values,
}) {
  final l10n = AppLocalizations.of(context);
  return showActionsMenu(
    context,
    position: position,
    actions: [
      for (final action in actions)
        if (action.appliesTo(entries))
          MenuAction(
            value: action,
            icon: action.icon,
            label: action.label(l10n),
            enabled: action.isEnabledFor(entries),
          ),
    ],
  );
}

class MenuAction<T> {
  const MenuAction({required this.value, required this.icon, required this.label, this.enabled = true});

  final T value;
  final IconData icon;
  final String label;
  final bool enabled;
}

Future<T?> showActionsMenu<T>(BuildContext context, {required Offset position, required List<MenuAction<T>> actions}) {
  if (WindowSizeClass.of(context) == WindowSizeClass.compact) {
    return showModalBottomSheet<T>(
      context: context,
      showDragHandle: true,
      builder: (context) => SafeArea(
        child: ListView(
          shrinkWrap: true,
          children: [
            for (final action in actions)
              ListTile(
                leading: Icon(action.icon),
                title: Text(action.label),
                enabled: action.enabled,
                onTap: () => Navigator.of(context).pop(action.value),
              ),
          ],
        ),
      ),
    );
  }
  return showMenu<T>(
    context: context,
    position: menuPositionAt(context, position),
    items: [
      for (final action in actions)
        PopupMenuItem(
          value: action.value,
          enabled: action.enabled,
          child: MenuItemLabel(icon: action.icon, label: action.label),
        ),
    ],
  );
}

RelativeRect menuPositionAt(BuildContext context, Offset globalPosition) {
  final overlay = Navigator.of(context).overlay?.context.findRenderObject();
  if (overlay is! RenderBox) {
    return RelativeRect.fill;
  }
  return RelativeRect.fromRect(overlay.globalToLocal(globalPosition) & Size.zero, Offset.zero & overlay.size);
}

Offset anchorPosition(BuildContext anchor) {
  final box = anchor.findRenderObject();
  return box is RenderBox ? box.localToGlobal(box.size.bottomLeft(Offset.zero)) : Offset.zero;
}

class MenuItemLabel extends StatelessWidget {
  const MenuItemLabel({super.key, required this.icon, required this.label});

  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) => Row(
    children: [
      Icon(icon, size: 18),
      const SizedBox(width: 12),
      Flexible(child: Text(label)),
    ],
  );
}

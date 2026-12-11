import 'dart:async';

import 'package:flutter/material.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/space_entry.dart';
import '../../core/widgets/navigation_list.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/item_actions_menu.dart';
import 'space_actions.dart';
import 'space_icons.dart';

class SpaceNavigationTile extends StatefulWidget {
  const SpaceNavigationTile({
    super.key,
    required this.space,
    required this.selected,
    required this.indent,
    required this.onTap,
  });

  static const _buttonSize = 32.0;

  final SpaceEntry space;
  final bool selected;
  final double indent;
  final VoidCallback onTap;

  @override
  State<SpaceNavigationTile> createState() => _SpaceNavigationTileState();
}

class _SpaceNavigationTileState extends State<SpaceNavigationTile> {
  bool _hovered = false;

  void _showActions(Offset position) => unawaited(SpaceActions(context).showActions(widget.space, position));

  @override
  Widget build(BuildContext context) {
    final space = widget.space;
    return MouseRegion(
      onEnter: (_) => setState(() => _hovered = true),
      onExit: (_) => setState(() => _hovered = false),
      child: NavigationTile(
        icon: SpaceIcon(icon: space.icon, color: space.color),
        label: space.name,
        selected: widget.selected,
        indent: widget.indent,
        onTap: widget.onTap,
        onSecondaryTapUp: (details) => _showActions(details.globalPosition),
        onLongPressStart: (details) => _showActions(details.globalPosition),
        trailing: SizedBox.square(
          dimension: SpaceNavigationTile._buttonSize,
          child: Visibility(
            visible: _hovered || widget.selected,
            maintainSize: true,
            maintainAnimation: true,
            maintainState: true,
            child: Builder(
              builder: (anchor) => IconButton(
                tooltip: AppLocalizations.of(context).moreActions,
                padding: EdgeInsets.zero,
                iconSize: 18,
                onPressed: () => _showActions(anchorPosition(anchor)),
                icon: const Icon(FluentIcons.more_vertical_24_regular),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

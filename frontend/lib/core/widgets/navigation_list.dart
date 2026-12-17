import 'package:flutter/material.dart';

import 'focus_outline.dart';

class NavigationList extends StatelessWidget {
  const NavigationList({super.key, required this.children, this.inline = false});

  final List<Widget> children;
  final bool inline;

  @override
  Widget build(BuildContext context) {
    final list = ListView(children: children);
    return inline ? Material(type: MaterialType.transparency, child: list) : Drawer(child: SafeArea(child: list));
  }
}

class NavigationTile extends StatelessWidget {
  const NavigationTile({
    super.key,
    required this.icon,
    required this.label,
    required this.selected,
    required this.onTap,
    this.selectedIcon,
    this.trailing,
    this.indent = 0,
    this.onSecondaryTapUp,
    this.onLongPressStart,
  });

  static const _height = 56.0;
  static const _outerPadding = EdgeInsets.symmetric(horizontal: 12);
  static const _start = 16.0;
  static const _end = 12.0;
  static const _gap = 12.0;

  final Widget icon;
  final Widget? selectedIcon;
  final String label;
  final bool selected;
  final VoidCallback onTap;
  final Widget? trailing;
  final double indent;
  final GestureTapUpCallback? onSecondaryTapUp;
  final GestureLongPressStartCallback? onLongPressStart;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final foreground = selected ? colors.onSecondaryContainer : colors.onSurfaceVariant;
    return Padding(
      padding: _outerPadding,
      child: GestureDetector(
        onSecondaryTapUp: onSecondaryTapUp,
        onLongPressStart: onLongPressStart,
        child: Semantics(
          selected: selected,
          button: true,
          child: KeyboardFocusOutline(
            shape: const StadiumBorder(),
            builder: (context, onFocusChange) => Material(
              color: selected ? colors.secondaryContainer : Colors.transparent,
              shape: const StadiumBorder(),
              clipBehavior: Clip.antiAlias,
              child: InkWell(
                onTap: onTap,
                onFocusChange: onFocusChange,
                child: SizedBox(
                  height: _height,
                  child: Padding(
                    padding: EdgeInsetsDirectional.only(start: _start + indent, end: _end),
                    child: IconTheme.merge(
                      data: IconThemeData(color: selected ? null : foreground),
                      child: Row(
                        children: [
                          selected ? selectedIcon ?? icon : icon,
                          const SizedBox(width: _gap),
                          Expanded(
                            child: Text(
                              label,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: theme.textTheme.labelLarge?.copyWith(color: foreground),
                            ),
                          ),
                          ?trailing,
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

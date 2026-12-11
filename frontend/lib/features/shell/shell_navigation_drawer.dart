import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/space_entry.dart';
import '../../app/router/routes.dart';
import '../../app/theme/app_tokens.dart';
import '../../core/widgets/navigation_list.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/storage_usage_indicator.dart';
import '../spaces/space_actions.dart';
import '../spaces/space_navigation_tile.dart';
import '../spaces/spaces_controller.dart';
import '../spaces/spaces_expanded.dart';
import 'new_item_button.dart';
import 'shell_destination.dart';

class ShellNavigationDrawer extends ConsumerWidget {
  static const _treeIndent = 24.0;

  const ShellNavigationDrawer({
    super.key,
    required this.selected,
    required this.selectedSpaceId,
    required this.onSelected,
    required this.onSpaceSelected,
    required this.currentFolderId,
    this.inline = false,
  });

  final ShellDestination? selected;
  final String? selectedSpaceId;
  final ValueChanged<ShellDestination> onSelected;
  final ValueChanged<SpaceEntry> onSpaceSelected;
  final String? currentFolderId;
  final bool inline;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final tokens = AppTokens.of(context);
    final expanded = ref.watch(spacesExpandedProvider);
    final spaces = ref.watch(spacesProvider).value ?? const <SpaceEntry>[];
    final spaceVisible = expanded && spaces.any((space) => space.id == selectedSpaceId);

    return NavigationList(
      inline: inline,
      children: [
        Padding(
          padding: EdgeInsets.fromLTRB(tokens.spacing, tokens.spacing / 2, tokens.spacing, tokens.spacing),
          child: Align(
            alignment: AlignmentDirectional.centerStart,
            child: NewItemButton(style: NewItemButtonStyle.extended, folderId: currentFolderId ?? Routes.rootFolderId),
          ),
        ),
        for (final destination in ShellDestination.navigation)
          NavigationTile(
            icon: Icon(destination.icon),
            selectedIcon: Icon(destination.selectedIcon),
            label: destination.label(l10n),
            selected: selectedSpaceId == null && selected == destination,
            onTap: () => onSelected(destination),
          ),
        Padding(
          padding: EdgeInsets.symmetric(horizontal: tokens.spacing, vertical: tokens.spacing / 2),
          child: const Divider(),
        ),
        NavigationTile(
          icon: Icon(ShellDestination.spaces.icon),
          selectedIcon: Icon(ShellDestination.spaces.selectedIcon),
          label: l10n.navigationSpaces,
          selected: selected == ShellDestination.spaces && !spaceVisible,
          onTap: () => onSelected(ShellDestination.spaces),
          trailing: IconButton(
            tooltip: expanded ? l10n.collapse : l10n.expand,
            visualDensity: VisualDensity.compact,
            iconSize: 18,
            onPressed: ref.read(spacesExpandedProvider.notifier).toggle,
            icon: Icon(expanded ? FluentIcons.chevron_down_24_regular : FluentIcons.chevron_right_24_regular),
          ),
        ),
        if (expanded) ...[
          for (final space in spaces)
            SpaceNavigationTile(
              space: space,
              selected: space.id == selectedSpaceId,
              indent: _treeIndent,
              onTap: () => onSpaceSelected(space),
            ),
          Padding(
            padding: EdgeInsetsDirectional.only(start: tokens.spacing + _treeIndent, end: tokens.spacing),
            child: Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextButton.icon(
                onPressed: () => unawaited(SpaceActions(context).create()),
                icon: const Icon(FluentIcons.add_24_regular),
                label: Text(l10n.newSpace),
              ),
            ),
          ),
        ],
        const StorageUsageIndicator(),
      ],
    );
  }
}

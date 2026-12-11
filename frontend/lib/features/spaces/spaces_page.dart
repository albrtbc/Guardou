import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/item_entry.dart';
import '../../app/router/routes.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/folder_header.dart';
import '../files/folder_states.dart';
import '../files/item_action.dart';
import '../files/item_browser.dart';
import 'space_actions.dart';
import 'spaces_controller.dart';

class SpacesPage extends ConsumerWidget {
  const SpacesPage({super.key});

  static const layoutKey = Routes.spaces;

  Future<void> _showActions(BuildContext context, WidgetRef ref, List<ItemEntry> targets, Offset position) async {
    final spaces = ref.read(spacesProvider).value ?? const [];
    final space = targets.length == 1 ? spaces.where((space) => space.root.id == targets.single.id).firstOrNull : null;
    if (space != null) {
      await SpaceActions(context).showActions(space, position);
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    return ItemBrowser(
      scope: layoutKey,
      layoutKey: layoutKey,
      items: spacesProvider.select((state) => state.whenData((spaces) => [for (final space in spaces) space.root])),
      header: ItemsHeader(
        title: Row(
          children: [
            Expanded(child: Text(l10n.navigationSpaces)),
            TextButton.icon(
              onPressed: () => unawaited(SpaceActions(context).create()),
              icon: const Icon(FluentIcons.add_24_regular, size: 18),
              label: Text(l10n.newSpace),
            ),
          ],
        ),
        layoutKey: layoutKey,
      ),
      empty: FolderMessage(
        icon: FluentIcons.people_team_24_regular,
        title: l10n.spacesEmptyTitle,
        message: l10n.spacesEmptyMessage,
      ),
      errorView: (error) => FolderErrorView(isRoot: true, error: error, onRetry: () => ref.invalidate(spacesProvider)),
      toolbarActions: const [ItemAction.download, ItemAction.details],
      showActions: (context, targets, position) => _showActions(context, ref, targets, position),
    );
  }
}

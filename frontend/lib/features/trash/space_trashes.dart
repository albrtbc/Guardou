import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/router/routes.dart';
import '../../app/theme/app_tokens.dart';
import '../../l10n/generated/app_localizations.dart';
import '../spaces/space_icons.dart';
import '../spaces/spaces_controller.dart';

class SpaceTrashes extends ConsumerWidget {
  const SpaceTrashes({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final spacing = AppTokens.of(context).spacing;
    final spaces = [...?ref.watch(spacesProvider).value?.where((space) => space.trashedItems > 0)];
    if (spaces.isEmpty) {
      return const SizedBox.shrink();
    }
    return Padding(
      padding: EdgeInsets.fromLTRB(spacing, spacing / 2, spacing, 0),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(l10n.spaceTrashes, style: Theme.of(context).textTheme.bodySmall),
          SizedBox(height: spacing / 2),
          Wrap(
            spacing: spacing / 2,
            runSpacing: spacing / 2,
            children: [
              for (final space in spaces)
                ActionChip(
                  avatar: SpaceIcon(icon: space.icon, color: space.color, size: 18),
                  label: Text(l10n.spaceTrashCount(space.name, space.trashedItems)),
                  onPressed: () => context.go(Routes.spaceTrash(space.id)),
                ),
            ],
          ),
        ],
      ),
    );
  }
}

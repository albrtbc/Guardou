import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../l10n/generated/app_localizations.dart';
import '../files/item_actions_menu.dart';
import 'space_actions.dart';
import 'spaces_controller.dart';

class SpaceManageButton extends ConsumerWidget {
  const SpaceManageButton({super.key, required this.spaceId});

  final String spaceId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final space = ref.watch(spaceProvider(spaceId));
    return Builder(
      builder: (anchor) => IconButton(
        tooltip: AppLocalizations.of(context).manageSpace,
        onPressed: space == null
            ? null
            : () => unawaited(SpaceActions(context).showActions(space, anchorPosition(anchor))),
        icon: const Icon(FluentIcons.settings_24_regular),
      ),
    );
  }
}

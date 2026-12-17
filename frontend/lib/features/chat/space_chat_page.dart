import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:go_router/go_router.dart';

import '../../app/router/routes.dart';
import '../../core/widgets/page_header.dart';
import '../../l10n/generated/app_localizations.dart';
import '../spaces/space_icons.dart';
import '../spaces/spaces_controller.dart';
import 'space_chat_view.dart';

class SpaceChatPage extends ConsumerWidget {
  const SpaceChatPage({super.key, required this.spaceId});

  final String spaceId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final space = ref.watch(spaceProvider(spaceId));
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        PageHeader(
          child: Row(
            children: [
              if (space != null) ...[SpaceIcon(icon: space.icon, color: space.color), const SizedBox(width: 12)],
              Expanded(child: Text(space == null ? l10n.chat : '${space.name} · ${l10n.chat}')),
              if (space != null)
                IconButton(
                  tooltip: l10n.actionOpen,
                  onPressed: () => context.go(Routes.folder(space.root.id)),
                  icon: const Icon(FluentIcons.folder_open_24_regular),
                ),
            ],
          ),
        ),
        Expanded(child: SpaceChatView(spaceId: spaceId)),
      ],
    );
  }
}

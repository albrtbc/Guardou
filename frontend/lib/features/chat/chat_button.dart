import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:go_router/go_router.dart';

import '../../app/router/routes.dart';
import '../../core/layout/window_size_class.dart';
import '../../l10n/generated/app_localizations.dart';
import '../spaces/spaces_controller.dart';
import 'chat_panel_controller.dart';

class ChatButton extends ConsumerWidget {
  const ChatButton({super.key, required this.spaceId});

  final String spaceId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final space = ref.watch(spaceProvider(spaceId));
    final unread = space?.unreadMessages ?? 0;
    final compact = WindowSizeClass.of(context) == WindowSizeClass.compact;
    return IconButton(
      tooltip: unread == 0 ? l10n.chat : l10n.chatUnread(unread),
      isSelected: !compact && ref.watch(chatPanelProvider),
      onPressed: space == null || space.locked
          ? null
          : compact
          ? () => context.go(Routes.spaceChat(spaceId))
          : ref.read(chatPanelProvider.notifier).toggle,
      icon: Badge.count(count: unread, isLabelVisible: unread > 0, child: const Icon(FluentIcons.chat_24_regular)),
      selectedIcon: Badge.count(
        count: unread,
        isLabelVisible: unread > 0,
        child: const Icon(FluentIcons.chat_24_filled),
      ),
    );
  }
}

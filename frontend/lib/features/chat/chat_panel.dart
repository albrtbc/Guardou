import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:go_router/go_router.dart';

import '../../app/router/routes.dart';
import '../../core/layout/window_size_class.dart';
import '../../l10n/generated/app_localizations.dart';
import 'chat_panel_controller.dart';
import 'space_chat_view.dart';

class ChatPanelLayout extends ConsumerWidget {
  const ChatPanelLayout({super.key, required this.spaceId, required this.child});

  static const _width = 360.0;

  final String? spaceId;
  final Widget child;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = spaceId;
    final sizeClass = WindowSizeClass.of(context);
    if (id == null || !ref.watch(chatPanelProvider) || sizeClass == WindowSizeClass.compact) {
      return child;
    }
    final panel = SizedBox(
      width: _width,
      child: FocusTraversalGroup(child: _ChatPanel(spaceId: id)),
    );
    if (sizeClass == WindowSizeClass.expanded) {
      return Row(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Expanded(child: child),
          const VerticalDivider(width: 1),
          panel,
        ],
      );
    }
    return Stack(
      children: [
        Positioned.fill(child: child),
        PositionedDirectional(
          top: 0,
          bottom: 0,
          end: 0,
          child: Material(elevation: 4, color: Theme.of(context).colorScheme.surface, child: panel),
        ),
      ],
    );
  }
}

class _ChatPanel extends ConsumerWidget {
  const _ChatPanel({required this.spaceId});

  final String spaceId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Padding(
          padding: const EdgeInsetsDirectional.fromSTEB(16, 8, 4, 0),
          child: Row(
            children: [
              const Icon(FluentIcons.chat_24_regular),
              const SizedBox(width: 8),
              Expanded(child: Text(l10n.chat, style: Theme.of(context).textTheme.titleMedium)),
              IconButton(
                tooltip: l10n.actionOpen,
                onPressed: () => context.go(Routes.spaceChat(spaceId)),
                icon: const Icon(FluentIcons.open_24_regular),
              ),
              IconButton(
                tooltip: l10n.close,
                onPressed: ref.read(chatPanelProvider.notifier).hide,
                icon: const Icon(FluentIcons.dismiss_24_regular),
              ),
            ],
          ),
        ),
        Expanded(child: SpaceChatView(spaceId: spaceId)),
      ],
    );
  }
}

import 'dart:async';
import 'dart:math';

import 'package:flutter/material.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:intl/intl.dart';

import '../../api/generated/models/chat_message_entry.dart';
import '../../core/widgets/user_avatar.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/item_actions_menu.dart';
import 'chat_attachment_tile.dart';
import 'chat_media_grid.dart';

class ChatMessageTile extends StatefulWidget {
  const ChatMessageTile({
    super.key,
    required this.message,
    required this.mine,
    required this.continued,
    required this.onDelete,
  });

  static const _avatarRadius = 14.0;
  static const _maximumBubbleWidth = 420.0;
  static const _bubbleWidthFactor = 0.8;
  static const _radius = Radius.circular(16);
  static const _tail = Radius.circular(4);

  final ChatMessageEntry message;
  final bool mine;
  final bool continued;
  final VoidCallback onDelete;

  @override
  State<ChatMessageTile> createState() => _ChatMessageTileState();
}

class _ChatMessageTileState extends State<ChatMessageTile> {
  bool _hovered = false;

  Future<void> _showActions(Offset position) async {
    final l10n = AppLocalizations.of(context);
    final delete = await showActionsMenu(
      context,
      position: position,
      actions: [MenuAction(value: true, icon: FluentIcons.delete_24_regular, label: l10n.chatDeleteMessage)],
    );
    if (delete ?? false) {
      widget.onDelete();
    }
  }

  @override
  Widget build(BuildContext context) {
    final mine = widget.mine;
    final l10n = AppLocalizations.of(context);
    final sender = widget.message.sender;
    final name = sender?.displayName ?? l10n.chatDeletedUser;
    final more = SizedBox.square(
      dimension: 32,
      child: Visibility(
        visible: _hovered,
        maintainSize: true,
        maintainAnimation: true,
        maintainState: true,
        child: Builder(
          builder: (anchor) => IconButton(
            tooltip: l10n.moreActions,
            padding: EdgeInsets.zero,
            iconSize: 18,
            onPressed: () => unawaited(_showActions(anchorPosition(anchor))),
            icon: const Icon(FluentIcons.more_vertical_24_regular),
          ),
        ),
      ),
    );
    return MouseRegion(
      onEnter: (_) => setState(() => _hovered = true),
      onExit: (_) => setState(() => _hovered = false),
      child: Padding(
        padding: EdgeInsets.fromLTRB(8, widget.continued ? 2 : 8, 8, 0),
        child: LayoutBuilder(
          builder: (context, constraints) => Row(
            mainAxisAlignment: mine ? MainAxisAlignment.end : MainAxisAlignment.start,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              if (!mine) ...[
                SizedBox(
                  width: ChatMessageTile._avatarRadius * 2,
                  child: widget.continued
                      ? null
                      : UserAvatar(
                          userId: sender?.id ?? '',
                          name: name,
                          hasPicture: sender?.hasPicture ?? false,
                          radius: ChatMessageTile._avatarRadius,
                        ),
                ),
                const SizedBox(width: 6),
              ],
              if (mine) more,
              ConstrainedBox(
                constraints: BoxConstraints(
                  maxWidth: min(
                    ChatMessageTile._maximumBubbleWidth,
                    constraints.maxWidth * ChatMessageTile._bubbleWidthFactor,
                  ),
                ),
                child: GestureDetector(
                  onLongPressStart: (details) => unawaited(_showActions(details.globalPosition)),
                  onSecondaryTapUp: (details) => unawaited(_showActions(details.globalPosition)),
                  child: _Bubble(message: widget.message, mine: mine, continued: widget.continued, name: name),
                ),
              ),
              if (!mine) more,
            ],
          ),
        ),
      ),
    );
  }
}

class _Bubble extends StatelessWidget {
  const _Bubble({required this.message, required this.mine, required this.continued, required this.name});

  final ChatMessageEntry message;
  final bool mine;
  final bool continued;
  final String name;

  BorderRadius get _shape {
    const radius = ChatMessageTile._radius;
    final corner = continued ? radius : ChatMessageTile._tail;
    return mine
        ? BorderRadius.only(topLeft: radius, topRight: corner, bottomLeft: radius, bottomRight: radius)
        : BorderRadius.only(topLeft: corner, topRight: radius, bottomLeft: radius, bottomRight: radius);
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    final background = mine ? scheme.primaryContainer : scheme.surfaceContainerHigh;
    final foreground = mine ? scheme.onPrimaryContainer : scheme.onSurface;
    final media = message.attachments.where(isChatMedia).toList();
    final files = message.attachments.where((entry) => !isChatMedia(entry)).toList();
    final time = DateFormat.jm(AppLocalizations.of(context).localeName).format(message.created.toLocal());
    return Material(
      color: background,
      borderRadius: _shape,
      child: Padding(
        padding: const EdgeInsets.all(4),
        child: IntrinsicWidth(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (!mine && !continued)
                Padding(
                  padding: const EdgeInsets.fromLTRB(6, 2, 6, 2),
                  child: Text(
                    name,
                    style: theme.textTheme.labelLarge?.copyWith(color: scheme.primary),
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
              if (media.isNotEmpty) ChatMediaGrid(media: media),
              for (final file in files)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: ChatAttachmentTile(entry: file, foreground: foreground),
                ),
              Padding(
                padding: const EdgeInsets.fromLTRB(6, 2, 6, 0),
                child: Wrap(
                  alignment: WrapAlignment.end,
                  crossAxisAlignment: WrapCrossAlignment.end,
                  spacing: 8,
                  children: [
                    if (message.text.isNotEmpty) Text(message.text, style: TextStyle(color: foreground)),
                    Padding(
                      padding: const EdgeInsets.only(bottom: 2),
                      child: Text(
                        time,
                        style: theme.textTheme.labelSmall?.copyWith(color: foreground.withValues(alpha: 0.65)),
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

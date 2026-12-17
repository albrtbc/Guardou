import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../api/generated/models/item_entry.dart';
import '../../app/router/routes.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/file_presentation.dart';
import '../files/files_service.dart';
import '../files/item_thumbnail.dart';
import '../files/item_type_presentation.dart';

void openChatAttachment(BuildContext context, ItemEntry entry) =>
    context.go(Routes.viewer(entry.id, back: GoRouterState.of(context).uri.toString()));

class ChatAttachmentTile extends ConsumerWidget {
  const ChatAttachmentTile({super.key, required this.entry, required this.foreground});

  static const _thumbnailSize = 40.0;

  final ItemEntry entry;
  final Color foreground;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final l10n = AppLocalizations.of(context);
    final icon = ItemIcon(entry);
    return Material(
      color: foreground.withValues(alpha: 0.06),
      borderRadius: BorderRadius.circular(8),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: () => openChatAttachment(context, entry),
        child: Padding(
          padding: const EdgeInsets.all(8),
          child: Row(
            children: [
              SizedBox.square(
                dimension: _thumbnailSize,
                child: entry.hasPreview
                    ? ClipRRect(
                        borderRadius: BorderRadius.circular(4),
                        child: ItemThumbnail(entry: entry, source: ref.watch(filesServiceProvider), placeholder: icon),
                      )
                    : Center(child: icon),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      entry.name,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: foreground),
                    ),
                    Text(
                      formatSize(entry.size, l10n.localeName),
                      style: theme.textTheme.bodySmall?.copyWith(color: foreground.withValues(alpha: 0.7)),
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

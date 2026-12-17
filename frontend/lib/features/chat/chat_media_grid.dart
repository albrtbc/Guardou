import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/item_entry.dart';
import '../../api/generated/models/item_type.dart';
import '../files/files_service.dart';
import '../files/item_thumbnail.dart';
import '../files/item_type_presentation.dart';
import 'chat_attachment_tile.dart';

bool isChatMedia(ItemEntry entry) => entry.hasPreview && (entry.type == ItemType.image || entry.type == ItemType.video);

class ChatMediaGrid extends StatelessWidget {
  const ChatMediaGrid({super.key, required this.media});

  static const width = 280.0;
  static const _gap = 4.0;
  static const _singleHeight = 220.0;
  static const _wideHeight = 160.0;
  static const _visible = 4;

  final List<ItemEntry> media;

  static const _half = (width - _gap) / 2;

  @override
  Widget build(BuildContext context) {
    final tiles = switch (media) {
      [final single] => [_MediaTile(entry: single, width: width, height: _singleHeight)],
      [final first, final second] => [
        _row([
          _MediaTile(entry: first, width: _half, height: _half),
          _MediaTile(entry: second, width: _half, height: _half),
        ]),
      ],
      [final first, final second, final third] => [
        _MediaTile(entry: first, width: width, height: _wideHeight),
        _row([
          _MediaTile(entry: second, width: _half, height: _half),
          _MediaTile(entry: third, width: _half, height: _half),
        ]),
      ],
      _ => [
        for (var row = 0; row < 2; row++)
          _row([
            for (var column = 0; column < 2; column++)
              _MediaTile(
                entry: media[row * 2 + column],
                width: _half,
                height: _half,
                hidden: row * 2 + column == _visible - 1 ? media.length - _visible : 0,
              ),
          ]),
      ],
    };
    return ClipRRect(
      borderRadius: BorderRadius.circular(12),
      child: SizedBox(
        width: width,
        child: Column(mainAxisSize: MainAxisSize.min, spacing: _gap, children: tiles),
      ),
    );
  }

  static Widget _row(List<Widget> children) =>
      Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: children);
}

class _MediaTile extends ConsumerWidget {
  const _MediaTile({required this.entry, required this.width, required this.height, this.hidden = 0});

  final ItemEntry entry;
  final double width;
  final double height;
  final int hidden;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final scheme = Theme.of(context).colorScheme;
    return SizedBox(
      width: width,
      height: height,
      child: Material(
        color: scheme.surfaceContainerHighest,
        child: InkWell(
          onTap: () => openChatAttachment(context, entry),
          child: Stack(
            fit: StackFit.expand,
            children: [
              ItemThumbnail(
                entry: entry,
                source: ref.watch(filesServiceProvider),
                placeholder: Center(child: ItemIcon(entry, size: 32)),
              ),
              if (entry.type == ItemType.video)
                const Center(
                  child: DecoratedBox(
                    decoration: BoxDecoration(color: Colors.black45, shape: BoxShape.circle),
                    child: Padding(
                      padding: EdgeInsets.all(8),
                      child: Icon(FluentIcons.play_24_filled, color: Colors.white),
                    ),
                  ),
                ),
              if (hidden > 0)
                ColoredBox(
                  color: Colors.black54,
                  child: Center(
                    child: Text(
                      '+$hidden',
                      style: Theme.of(context).textTheme.headlineMedium?.copyWith(color: Colors.white),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

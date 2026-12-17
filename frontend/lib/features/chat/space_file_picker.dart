import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/item_entry.dart';
import '../../api/generated/models/item_kind.dart';
import '../../core/layout/window_size_class.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/file_arrangement.dart';
import '../files/file_presentation.dart';
import '../files/folder_controller.dart';
import '../files/item_type_presentation.dart';

Future<List<ItemEntry>?> showSpaceFilePicker(BuildContext context, {required String rootFolderId}) {
  final picker = _SpaceFilePicker(rootFolderId: rootFolderId);
  return showDialog<List<ItemEntry>>(
    context: context,
    builder: (context) => WindowSizeClass.of(context) == WindowSizeClass.compact
        ? Dialog.fullscreen(child: picker)
        : Dialog(
            child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 480, maxHeight: 560), child: picker),
          ),
  );
}

class _SpaceFilePicker extends ConsumerStatefulWidget {
  const _SpaceFilePicker({required this.rootFolderId});

  final String rootFolderId;

  @override
  ConsumerState<_SpaceFilePicker> createState() => _SpaceFilePickerState();
}

class _SpaceFilePickerState extends ConsumerState<_SpaceFilePicker> {
  late String _folderId = widget.rootFolderId;
  final _selected = <String, ItemEntry>{};

  void _toggle(ItemEntry file) => setState(() {
    if (_selected.remove(file.id) == null) {
      _selected[file.id] = file;
    }
  });

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final folder = ref.watch(folderControllerProvider(_folderId)).value;
    final items = [...?folder?.items]
      ..sort((a, b) => a.kind == b.kind ? compareNatural(a.name, b.name) : (a.kind == ItemKind.folder ? -1 : 1));
    final parentId = _folderId == widget.rootFolderId ? null : folder?.entry.parentId;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(24, 24, 24, 8),
          child: Text(l10n.chatPickFilesTitle, style: Theme.of(context).textTheme.headlineSmall),
        ),
        ListTile(
          leading: parentId == null
              ? const Icon(FluentIcons.home_24_regular)
              : IconButton(
                  tooltip: l10n.parentFolder,
                  icon: const Icon(FluentIcons.arrow_left_24_regular),
                  onPressed: () => setState(() => _folderId = parentId),
                ),
          title: Text(folder == null ? l10n.loading : folderLabel(folder.entry, l10n, space: folder.space)),
        ),
        const Divider(height: 1),
        Expanded(
          child: folder == null
              ? const Center(child: CircularProgressIndicator())
              : ListView(
                  children: [
                    for (final item in items)
                      item.kind == ItemKind.folder
                          ? ListTile(
                              leading: ItemIcon(item),
                              title: Text(item.name, overflow: TextOverflow.ellipsis),
                              trailing: const Icon(FluentIcons.chevron_right_24_regular),
                              onTap: () => setState(() => _folderId = item.id),
                            )
                          : CheckboxListTile(
                              secondary: ItemIcon(item),
                              title: Text(item.name, overflow: TextOverflow.ellipsis),
                              subtitle: Text(formatSize(item.size, l10n.localeName)),
                              value: _selected.containsKey(item.id),
                              onChanged: (_) => _toggle(item),
                            ),
                  ],
                ),
        ),
        const Divider(height: 1),
        Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.cancel)),
              const SizedBox(width: 8),
              FilledButton(
                onPressed: _selected.isEmpty ? null : () => Navigator.of(context).pop(_selected.values.toList()),
                child: Text(l10n.chatAttachSelected(_selected.length)),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

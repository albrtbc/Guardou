import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../../api/generated/models/item_kind.dart';
import '../../../app/router/routes.dart';
import '../../../api/generated/models/space_entry.dart';
import '../../../core/layout/window_size_class.dart';
import '../../../l10n/generated/app_localizations.dart';
import '../../spaces/space_icons.dart';
import '../../spaces/spaces_controller.dart';
import '../file_arrangement.dart';
import '../file_presentation.dart';
import '../files_service.dart';
import '../folder_controller.dart';
import 'name_dialog.dart';

Future<String?> showDestinationPicker(
  BuildContext context, {
  required String title,
  required String confirmLabel,
  required String startFolderId,
  required Set<String> excludedIds,
  bool otherLocations = false,
}) {
  final picker = _DestinationPicker(
    title: title,
    confirmLabel: confirmLabel,
    startFolderId: startFolderId,
    excludedIds: excludedIds,
    otherLocations: otherLocations,
  );
  return showDialog<String>(
    context: context,
    builder: (context) => WindowSizeClass.of(context) == WindowSizeClass.compact
        ? Dialog.fullscreen(child: picker)
        : Dialog(
            child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 480, maxHeight: 560), child: picker),
          ),
  );
}

class _DestinationPicker extends ConsumerStatefulWidget {
  const _DestinationPicker({
    required this.title,
    required this.confirmLabel,
    required this.startFolderId,
    required this.excludedIds,
    required this.otherLocations,
  });

  final String title;
  final String confirmLabel;
  final String startFolderId;
  final Set<String> excludedIds;
  final bool otherLocations;

  @override
  ConsumerState<_DestinationPicker> createState() => _DestinationPickerState();
}

class _DestinationPickerState extends ConsumerState<_DestinationPicker> {
  late String? _folderId = widget.startFolderId;

  Future<void> _createFolder() async {
    final l10n = AppLocalizations.of(context);
    final name = await showNameDialog(
      context,
      title: l10n.newFolder,
      confirmLabel: l10n.create,
      initialName: l10n.untitledFolder,
    );
    if (name == null) {
      return;
    }
    final parentId = _folderId;
    if (parentId == null) {
      return;
    }
    final folder = await ref.read(filesServiceProvider).createFolder(parentId, name);
    ref.invalidate(folderControllerProvider);
    ref.invalidate(childrenControllerProvider);
    setState(() => _folderId = folder.id);
  }

  bool get _hasLocations => widget.otherLocations && (ref.watch(spacesProvider).value?.isNotEmpty ?? false);

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final folderId = _folderId;
    if (folderId == null) {
      return _Frame(
        title: widget.title,
        leading: const Icon(FluentIcons.globe_24_regular),
        location: l10n.locations,
        content: _Locations(
          spaces: ref.watch(spacesProvider).value ?? const <SpaceEntry>[],
          onSelected: (id) => setState(() => _folderId = id),
        ),
        actions: _Actions(confirmLabel: widget.confirmLabel, onCreate: null, destinationId: null),
      );
    }
    final folder = ref.watch(folderControllerProvider(folderId)).value;
    final parentId = folder?.entry.parentId;
    final subfolders = [
      ...?folder?.items?.where((item) => item.kind == ItemKind.folder && !widget.excludedIds.contains(item.id)),
    ]..sort((a, b) => compareNatural(a.name, b.name));
    final canAdd = folder?.entry.permissions.canAddChildren ?? false;

    return _Frame(
      title: widget.title,
      leading: switch (parentId) {
        final parentId? => _BackButton(onPressed: () => setState(() => _folderId = parentId)),
        null when _hasLocations => _BackButton(onPressed: () => setState(() => _folderId = null)),
        null => const Icon(FluentIcons.home_24_regular),
      },
      location: folder == null ? l10n.loading : folderLabel(folder.entry, l10n, space: folder.space),
      content: folder == null
          ? const Center(child: CircularProgressIndicator())
          : ListView(
              children: [
                for (final subfolder in subfolders)
                  ListTile(
                    leading: const Icon(FluentIcons.folder_24_regular),
                    title: Text(subfolder.name, overflow: TextOverflow.ellipsis),
                    trailing: const Icon(FluentIcons.chevron_right_24_regular),
                    onTap: () => setState(() => _folderId = subfolder.id),
                  ),
              ],
            ),
      actions: _Actions(
        confirmLabel: widget.confirmLabel,
        onCreate: canAdd ? _createFolder : null,
        destinationId: canAdd ? folder?.entry.id ?? Routes.rootFolderId : null,
      ),
    );
  }
}

class _Frame extends StatelessWidget {
  const _Frame({
    required this.title,
    required this.leading,
    required this.location,
    required this.content,
    required this.actions,
  });

  final String title;
  final Widget leading;
  final String location;
  final Widget content;
  final Widget actions;

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(24, 24, 24, 8),
        child: Text(title, style: Theme.of(context).textTheme.headlineSmall),
      ),
      ListTile(leading: leading, title: Text(location)),
      const Divider(height: 1),
      Expanded(child: content),
      const Divider(height: 1),
      actions,
    ],
  );
}

class _BackButton extends StatelessWidget {
  const _BackButton({required this.onPressed});

  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) => IconButton(
    tooltip: AppLocalizations.of(context).parentFolder,
    icon: const Icon(FluentIcons.arrow_left_24_regular),
    onPressed: onPressed,
  );
}

class _Locations extends StatelessWidget {
  const _Locations({required this.spaces, required this.onSelected});

  final List<SpaceEntry> spaces;
  final ValueChanged<String> onSelected;

  @override
  Widget build(BuildContext context) => ListView(
    children: [
      ListTile(
        leading: const Icon(FluentIcons.folder_24_regular),
        title: Text(AppLocalizations.of(context).myFiles),
        trailing: const Icon(FluentIcons.chevron_right_24_regular),
        onTap: () => onSelected(Routes.rootFolderId),
      ),
      for (final space in spaces)
        ListTile(
          leading: SpaceIcon(icon: space.icon, color: space.color),
          title: Text(space.name, overflow: TextOverflow.ellipsis),
          trailing: const Icon(FluentIcons.chevron_right_24_regular),
          onTap: () => onSelected(space.root.id),
        ),
    ],
  );
}

class _Actions extends StatelessWidget {
  const _Actions({required this.confirmLabel, required this.onCreate, required this.destinationId});

  final String confirmLabel;
  final VoidCallback? onCreate;
  final String? destinationId;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final destination = destinationId;
    return Padding(
      padding: const EdgeInsets.all(16),
      child: Row(
        children: [
          IconButton(tooltip: l10n.newFolder, onPressed: onCreate, icon: const Icon(FluentIcons.folder_add_24_regular)),
          const Spacer(),
          TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.cancel)),
          const SizedBox(width: 8),
          FilledButton(
            onPressed: destination == null ? null : () => Navigator.of(context).pop(destination),
            child: Text(confirmLabel),
          ),
        ],
      ),
    );
  }
}

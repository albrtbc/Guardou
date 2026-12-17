import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart';
import 'package:go_router/go_router.dart';

import '../../api/generated/models/item_entry.dart';
import '../../api/generated/models/item_kind.dart';
import '../../core/layout/window_size_class.dart';
import '../../l10n/generated/app_localizations.dart';
import '../shortcuts/app_command.dart';
import 'details_panel.dart';
import 'details_panel_controller.dart';
import 'drag_select_area.dart';
import 'file_actions.dart';
import 'file_arrangement.dart';
import 'file_drop_target.dart';
import 'file_grid_view.dart';
import 'file_list_view.dart';
import 'file_view_settings.dart';
import 'files_service.dart';
import 'folder_layouts.dart';
import 'item_action.dart';
import 'item_actions_menu.dart';
import 'item_clipboard.dart';
import 'item_drag.dart';
import 'item_interactions.dart';
import 'item_navigation.dart';
import 'new_item_menu.dart';
import 'selection.dart';
import 'selection_controller.dart';
import 'selection_toolbar.dart';

class ItemBrowser extends ConsumerStatefulWidget {
  const ItemBrowser({
    super.key,
    required this.scope,
    required this.layoutKey,
    required this.items,
    required this.header,
    required this.empty,
    required this.errorView,
    this.folder,
    this.parentRoute,
    this.focusedItemId,
    this.menuActions = ItemAction.values,
    this.toolbarActions = defaultToolbarActions,
    this.showActions,
  });

  static const defaultToolbarActions = [
    ItemAction.download,
    ItemAction.share,
    ItemAction.star,
    ItemAction.unstar,
    ItemAction.move,
    ItemAction.copy,
    ItemAction.rename,
    ItemAction.trash,
    ItemAction.details,
  ];

  static const _panelWidth = 320.0;

  final String scope;
  final String layoutKey;
  final ProviderListenable<AsyncValue<List<ItemEntry>>> items;
  final Widget header;
  final Widget empty;
  final Widget Function(Object error) errorView;
  final ItemEntry? folder;
  final String? parentRoute;
  final String? focusedItemId;
  final List<ItemAction> menuActions;
  final List<ItemAction> toolbarActions;
  final Future<void> Function(BuildContext context, List<ItemEntry> targets, Offset position)? showActions;

  @override
  ConsumerState<ItemBrowser> createState() => _ItemBrowserState();
}

class _ItemBrowserState extends ConsumerState<ItemBrowser> {
  final _keys = ItemKeyRegistry();
  final _focus = FocusNode();
  late String? _pendingFocus = widget.focusedItemId;

  SelectionController get _selection => ref.read(selectionControllerProvider(widget.scope).notifier);

  @override
  void initState() {
    super.initState();
    ref.listenManual(widget.items, (_, next) {
      if (next.value case final items?) {
        _onLoaded(items);
      }
    }, fireImmediately: true);
    FocusManager.instance.addHighlightModeListener(_onHighlightModeChanged);
  }

  @override
  void dispose() {
    FocusManager.instance.removeHighlightModeListener(_onHighlightModeChanged);
    _focus.dispose();
    super.dispose();
  }

  void _onHighlightModeChanged(FocusHighlightMode mode) => setState(() {});

  bool get _focusVisible => _focus.hasFocus && FocusManager.instance.highlightMode == FocusHighlightMode.traditional;

  void _onLoaded(List<ItemEntry> items) {
    final ids = [for (final item in items) item.id];
    final focus = _pendingFocus;
    _pendingFocus = null;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) {
        return;
      }
      _selection.retainOnly(ids);
      if (focus != null && ids.contains(focus)) {
        _selection.select(focus);
      }
    });
  }

  List<ItemEntry> _targetsFor(ItemEntry entry, List<ItemEntry> entries) {
    final selection = ref.read(selectionControllerProvider(widget.scope));
    if (selection.contains(entry.id)) {
      return entries.where((item) => selection.contains(item.id)).toList();
    }
    _selection.select(entry.id);
    return [entry];
  }

  Future<void> _showActions(List<ItemEntry> targets, Offset position) async {
    if (widget.showActions case final show?) {
      return show(context, targets, position);
    }
    final action = await showItemActions(context, entries: targets, position: position, actions: widget.menuActions);
    if (action != null && mounted) {
      await FileActions(context).perform(action, targets);
    }
  }

  void _tap(ItemEntry entry, List<String> order, Selection selection) {
    _focus.requestFocus();
    final keyboard = HardwareKeyboard.instance;
    if (keyboard.isShiftPressed) {
      _selection.extendTo(entry.id, order);
    } else if (selection.checkboxMode || keyboard.isControlPressed || keyboard.isMetaPressed) {
      _selection.toggle(entry.id);
    } else {
      _selection.select(entry.id);
    }
  }

  ItemDragging? _dragging(List<ItemEntry> selected, Selection selection) {
    if (widget.folder == null) {
      return null;
    }
    final selectedMovable = ItemAction.move.isEnabledFor(selected);
    return ItemDragging(
      itemsFor: (entry) => switch (selection.contains(entry.id)) {
        true => selectedMovable ? selected : null,
        false => ItemAction.move.isEnabledFor([entry]) ? [entry] : null,
      },
      onStarted: (entry) {
        if (!selection.contains(entry.id)) {
          _selection.select(entry.id);
        }
      },
    );
  }

  ItemInteractions _interactions(List<ItemEntry> entries, List<ItemEntry> selected, Selection selection) {
    final order = [for (final entry in entries) entry.id];
    return ItemInteractions(
      selection: selection,
      openOnTap: WindowSizeClass.of(context) == WindowSizeClass.compact,
      onTap: (entry) => _tap(entry, order, selection),
      onOpen: (entry) => unawaited(FileActions(context).open(entry)),
      onLongPress: (entry) => _selection.startCheckboxMode(entry.id),
      onContextMenu: (entry, position) => unawaited(_showActions(_targetsFor(entry, entries), position)),
      onMore: (entry, anchor) => unawaited(_showActions(_targetsFor(entry, entries), anchorPosition(anchor))),
      keyFor: _keys.keyFor,
      decorate: (entry, child) => entry.kind == ItemKind.folder
          ? FileDropTarget(folderId: entry.id, enabled: entry.permissions.canAddChildren, child: child)
          : child,
      source: ref.read(filesServiceProvider),
      dragging: _dragging(selected, selection),
      focusedId: _focusVisible ? selection.lead : null,
      cutIds: ref.watch(itemClipboardProvider)?.cutIds ?? const {},
    );
  }

  Widget _header(List<ItemEntry> selected, Selection selection) {
    if (selection.isEmpty) {
      return widget.header;
    }
    final l10n = AppLocalizations.of(context);
    return SelectionToolbar(
      count: selected.length,
      onClear: _selection.clear,
      onMore: (anchor) => unawaited(_showActions(selected, anchorPosition(anchor))),
      actions: [
        for (final action in widget.toolbarActions.where((action) => action.appliesTo(selected)))
          ToolbarAction(
            icon: action.icon,
            label: action.label(l10n),
            onPressed: action.isEnabledFor(selected)
                ? () => unawaited(FileActions(context).perform(action, selected))
                : null,
          ),
      ],
    );
  }

  Widget _withDropTarget(Widget child) {
    final folder = widget.folder;
    return folder == null
        ? child
        : FileDropTarget(folderId: folder.id, enabled: folder.permissions.canAddChildren, child: child);
  }

  void Function(Offset position)? _newItemMenu() {
    final folder = widget.folder;
    return folder != null && folder.permissions.canAddChildren
        ? (position) => unawaited(showNewItemMenu(context, folderId: folder.id, position: position))
        : null;
  }

  void _moveTo(String? target, List<String> order, {required bool extend}) {
    if (target == null) {
      return;
    }
    if (extend) {
      _selection.extendTo(target, order);
    } else {
      _selection.select(target);
    }
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        ItemNavigation(_keys, order).reveal(target);
      }
    });
  }

  VoidCallback _step(AxisDirection direction, List<String> order, Selection selection, {required bool extend}) =>
      () => _moveTo(ItemNavigation(_keys, order).neighbor(selection.lead, direction), order, extend: extend);

  VoidCallback _toEdge(List<String> order, {required bool last, required bool extend}) =>
      () => _moveTo(ItemNavigation(_keys, order).edge(last: last), order, extend: extend);

  ItemEntry? _leadEntry(List<ItemEntry> entries, Selection selection) =>
      entries.where((entry) => entry.id == selection.lead && selection.contains(entry.id)).firstOrNull;

  VoidCallback? _ifEnabled(ItemAction action, List<ItemEntry> selected, void Function() perform) =>
      action.isEnabledFor(selected) ? perform : null;

  VoidCallback? _paste() {
    final folder = widget.folder;
    return folder != null && folder.permissions.canAddChildren && ref.watch(itemClipboardProvider) != null
        ? () => unawaited(FileActions(context).paste(folder.id))
        : null;
  }

  VoidCallback? _showActionsFor(ItemEntry? lead, List<ItemEntry> selected) => switch (lead) {
    final lead? => () {
      if (_keys.contextOf(lead.id) case final anchor?) {
        unawaited(_showActions(selected, anchorPosition(anchor)));
      }
    },
    null => null,
  };

  Map<AppCommand, VoidCallback?> _handlers(List<ItemEntry> entries, List<ItemEntry> selected, Selection selection) {
    final order = [for (final entry in entries) entry.id];
    final lead = _leadEntry(entries, selection);
    final actions = FileActions(context);
    final layoutKey = widget.layoutKey;
    return {
      AppCommand.focusUp: _step(AxisDirection.up, order, selection, extend: false),
      AppCommand.focusDown: _step(AxisDirection.down, order, selection, extend: false),
      AppCommand.focusLeft: _step(AxisDirection.left, order, selection, extend: false),
      AppCommand.focusRight: _step(AxisDirection.right, order, selection, extend: false),
      AppCommand.extendUp: _step(AxisDirection.up, order, selection, extend: true),
      AppCommand.extendDown: _step(AxisDirection.down, order, selection, extend: true),
      AppCommand.extendLeft: _step(AxisDirection.left, order, selection, extend: true),
      AppCommand.extendRight: _step(AxisDirection.right, order, selection, extend: true),
      AppCommand.focusFirst: _toEdge(order, last: false, extend: false),
      AppCommand.focusLast: _toEdge(order, last: true, extend: false),
      AppCommand.extendFirst: _toEdge(order, last: false, extend: true),
      AppCommand.extendLast: _toEdge(order, last: true, extend: true),
      AppCommand.open: switch (selected.length == 1 ? selected.single : lead) {
        final entry? => () => unawaited(actions.open(entry)),
        null => null,
      },
      AppCommand.parent: switch (widget.parentRoute) {
        final route? => () => context.go(route),
        null => null,
      },
      AppCommand.selectAll: () => _selection.selectAll(order),
      AppCommand.clearSelection: selection.isEmpty ? null : _selection.clear,
      AppCommand.showActions: _showActionsFor(lead, selected),
      AppCommand.rename: _ifEnabled(ItemAction.rename, selected, () => unawaited(actions.rename(selected.single))),
      AppCommand.trash: _ifEnabled(ItemAction.trash, selected, () => unawaited(actions.trash(selected))),
      AppCommand.copy: _ifEnabled(ItemAction.copy, selected, () => actions.copyToClipboard(selected)),
      AppCommand.cut: _ifEnabled(ItemAction.move, selected, () => actions.cutToClipboard(selected)),
      AppCommand.paste: _paste(),
      AppCommand.download: _ifEnabled(ItemAction.download, selected, () => unawaited(actions.download(selected))),
      AppCommand.toggleLayout: () => ref.read(folderLayoutsProvider.notifier).toggle(layoutKey),
    };
  }

  Widget _contents(List<ItemEntry> entries, Selection selection, {required double reservedWidth}) {
    final layout = ref.watch(folderLayoutsProvider.select((layouts) => layouts.of(widget.layoutKey)));
    final scrollKey = '${widget.layoutKey}:${layout.name}';
    final selected = entries.where((entry) => selection.contains(entry.id)).toList();
    final interactions = _interactions(entries, selected, selection);

    return _withDropTarget(
      CommandShortcuts(
        handlers: _handlers(entries, selected, selection),
        child: Focus(
          focusNode: _focus,
          autofocus: true,
          onFocusChange: (_) => setState(() {}),
          child: DragSelectArea(
            registry: _keys,
            onBackgroundTap: () {
              _focus.requestFocus();
              _selection.clear();
            },
            onBackgroundSecondaryTap: _newItemMenu(),
            onSelect: (ids, {required additive}) =>
                _selection.replace(Selection(ids: additive ? {...selection.ids, ...ids} : ids)),
            child: switch ((entries.isEmpty, layout)) {
              (true, _) => widget.empty,
              (false, FileLayout.list) => FileListView(
                entries: entries,
                interactions: interactions,
                scrollKey: scrollKey,
              ),
              (false, FileLayout.grid) => FileGridView(
                reservedWidth: reservedWidth,
                entries: entries,
                interactions: interactions,
                scrollKey: scrollKey,
              ),
            },
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final itemsState = ref.watch(widget.items);
    final selection = ref.watch(selectionControllerProvider(widget.scope));
    final settings = ref.watch(fileViewSettingsProvider);
    final detailsOpen = ref.watch(detailsPanelProvider);
    final sizeClass = WindowSizeClass.of(context);
    final entries = arrangeEntries(itemsState.value ?? const [], settings);
    final selected = entries.where((entry) => selection.contains(entry.id)).toList();

    final body = switch (itemsState) {
      AsyncValue(hasValue: true) => _contents(
        entries,
        selection,
        reservedWidth: detailsOpen && sizeClass == WindowSizeClass.expanded ? ItemBrowser._panelWidth + 1 : 0,
      ),
      AsyncValue(:final error?) => widget.errorView(error),
      _ => Center(child: CircularProgressIndicator(semanticsLabel: AppLocalizations.of(context).loading)),
    };
    final page = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        FocusTraversalGroup(child: _header(selected, selection)),
        Expanded(child: body),
      ],
    );
    if (!detailsOpen || sizeClass == WindowSizeClass.compact) {
      return page;
    }

    final panel = SizedBox(
      width: ItemBrowser._panelWidth,
      child: FocusTraversalGroup(
        child: DetailsPanel(
          entry: selected.length == 1 ? selected.single : (selected.isEmpty ? widget.folder : null),
          selectedCount: selected.length,
          onClose: ref.read(detailsPanelProvider.notifier).hide,
        ),
      ),
    );
    if (sizeClass == WindowSizeClass.expanded) {
      return Row(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Expanded(child: page),
          const VerticalDivider(width: 1),
          panel,
        ],
      );
    }
    return Stack(
      children: [
        Positioned.fill(child: page),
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

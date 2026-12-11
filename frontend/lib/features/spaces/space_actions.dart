import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../api/generated/models/space_entry.dart';
import '../../app/router/routes.dart';
import '../../l10n/generated/app_localizations.dart';
import '../auth/session_controller.dart';
import '../files/dialogs/confirm_dialog.dart';
import '../files/file_views.dart';
import '../files/item_actions_menu.dart';
import 'space_action.dart';
import 'space_dialog.dart';
import 'space_members_dialog.dart';
import 'spaces_controller.dart';
import 'spaces_service.dart';

class SpaceActions {
  SpaceActions(this._context)
    : _container = ProviderScope.containerOf(_context, listen: false),
      _messenger = ScaffoldMessenger.of(_context),
      _l10n = AppLocalizations.of(_context);

  final BuildContext _context;
  final ProviderContainer _container;
  final ScaffoldMessengerState _messenger;
  final AppLocalizations _l10n;

  SpacesService get _spaces => _container.read(spacesServiceProvider);

  List<SpaceAction> available(SpaceEntry space) =>
      SpaceAction.of(space, _container.read(sessionControllerProvider).value?.id ?? '');

  Future<void> perform(SpaceAction action, SpaceEntry space) => switch (action) {
    SpaceAction.open => open(space),
    SpaceAction.settings => edit(space),
    SpaceAction.share || SpaceAction.members => showSpaceMembersDialog(_context, space),
    SpaceAction.trash => openTrash(space),
    SpaceAction.leave => leave(space),
    SpaceAction.delete => delete(space),
  };

  Future<void> showActions(SpaceEntry space, Offset position) async {
    final action = await showActionsMenu(
      _context,
      position: position,
      actions: [
        for (final action in available(space)) MenuAction(value: action, icon: action.icon, label: action.label(_l10n)),
      ],
    );
    if (action != null) {
      await perform(action, space);
    }
  }

  Future<void> open(SpaceEntry space) async => _context.go(Routes.folder(space.root.id));

  Future<void> openTrash(SpaceEntry space) async => _context.go(Routes.spaceTrash(space.id));

  Future<void> create() async {
    final request = await showSpaceDialog(_context);
    if (request != null) {
      await _guard(() => _spaces.create(request), done: _l10n.spaceCreated(request.name));
    }
  }

  Future<void> edit(SpaceEntry space) async {
    final request = await showSpaceDialog(_context, space: space);
    if (request != null) {
      await _guard(() => _spaces.update(space.id, request), done: _l10n.spaceSaved);
    }
  }

  Future<void> leave(SpaceEntry space) async {
    final userId = _container.read(sessionControllerProvider).value?.id;
    final confirmed = await showConfirmDialog(
      _context,
      title: _l10n.leaveSpaceTitle(space.name),
      message: _l10n.leaveSpaceMessage,
      confirmLabel: _l10n.leaveSpace,
    );
    if (confirmed && userId != null) {
      await _guard(() => _spaces.removeMember(space.id, userId), done: _l10n.spaceLeft);
    }
  }

  Future<void> delete(SpaceEntry space) async {
    final confirmed = await showConfirmDialog(
      _context,
      title: _l10n.deleteSpaceTitle(space.name),
      message: _l10n.deleteSpaceMessage,
      confirmLabel: _l10n.deleteSpace,
    );
    if (confirmed) {
      await _guard(() => _spaces.delete(space.id), done: _l10n.spaceDeleted);
    }
  }

  Future<void> _guard(Future<void> Function() operation, {required String done}) async {
    try {
      await operation();
      _show(done);
    } on DioException {
      _show(_l10n.genericError);
    } finally {
      _container.invalidate(spacesProvider);
      refreshFileViews(_container.invalidate);
    }
  }

  void _show(String message) => _messenger
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}

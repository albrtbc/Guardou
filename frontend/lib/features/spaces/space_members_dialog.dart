import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/space_entry.dart';
import '../../api/generated/models/user_summary.dart';
import '../../core/widgets/user_avatar.dart';
import '../../l10n/generated/app_localizations.dart';
import '../users/user_search_field.dart';
import 'spaces_controller.dart';
import 'spaces_service.dart';

Future<void> showSpaceMembersDialog(BuildContext context, SpaceEntry space) => showDialog<void>(
  context: context,
  builder: (_) => _SpaceMembersDialog(space: space),
);

class _SpaceMembersDialog extends ConsumerStatefulWidget {
  const _SpaceMembersDialog({required this.space});

  static const _width = 440.0;

  final SpaceEntry space;

  @override
  ConsumerState<_SpaceMembersDialog> createState() => _SpaceMembersDialogState();
}

class _SpaceMembersDialogState extends ConsumerState<_SpaceMembersDialog> {
  late SpaceEntry _space = widget.space;
  bool _failed = false;

  SpacesService get _service => ref.read(spacesServiceProvider);

  Future<void> _change(Future<SpaceEntry> Function() operation) async {
    try {
      final space = await operation();
      if (mounted) {
        setState(() {
          _space = space;
          _failed = false;
        });
      }
    } on DioException {
      if (mounted) {
        setState(() => _failed = true);
      }
    } finally {
      ref.invalidate(spacesProvider);
    }
  }

  Future<void> _add(UserSummary user) => _change(() => _service.addMember(_space.id, user.id));

  Future<void> _remove(UserSummary user) => _change(() async {
    await _service.removeMember(_space.id, user.id);
    return _space.copyWith(members: [..._space.members.where((member) => member.id != user.id)]);
  });

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final manage = _space.canManage;
    return AlertDialog(
      title: Text(manage ? l10n.shareTitle(_space.name) : l10n.spaceMembers),
      content: SizedBox(
        width: _SpaceMembersDialog._width,
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (manage)
                UserSearchField(
                  label: l10n.spaceAddMembers,
                  excluded: {_space.owner.id, for (final member in _space.members) member.id},
                  onSelected: _add,
                ),
              if (_failed)
                Padding(
                  padding: const EdgeInsets.only(top: 8),
                  child: Text(l10n.genericError, style: TextStyle(color: Theme.of(context).colorScheme.error)),
                ),
              const SizedBox(height: 8),
              _MemberTile(user: _space.owner, role: l10n.spaceOwner),
              for (final member in _space.members)
                _MemberTile(user: member, onRemove: manage ? () => _remove(member) : null),
            ],
          ),
        ),
      ),
      actions: [TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.done))],
    );
  }
}

class _MemberTile extends StatelessWidget {
  const _MemberTile({required this.user, this.role, this.onRemove});

  static const _avatarRadius = 18.0;

  final UserSummary user;
  final String? role;
  final VoidCallback? onRemove;

  @override
  Widget build(BuildContext context) {
    final remove = onRemove;
    final label = role;
    return ListTile(
      contentPadding: EdgeInsets.zero,
      leading: UserAvatar(userId: user.id, name: user.displayName, hasPicture: user.hasPicture, radius: _avatarRadius),
      title: Text(user.displayName, overflow: TextOverflow.ellipsis),
      subtitle: Text(user.email, overflow: TextOverflow.ellipsis),
      trailing: switch ((label, remove)) {
        (final String label, _) => Text(label),
        (_, final VoidCallback remove) => IconButton(
          tooltip: AppLocalizations.of(context).spaceRemoveMember,
          onPressed: remove,
          icon: const Icon(FluentIcons.dismiss_24_regular),
        ),
        _ => null,
      },
    );
  }
}

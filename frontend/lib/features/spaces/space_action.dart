import 'package:flutter/widgets.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/space_entry.dart';
import '../../l10n/generated/app_localizations.dart';

enum SpaceAction {
  open(FluentIcons.open_24_regular),
  chat(FluentIcons.chat_24_regular),
  unlock(FluentIcons.lock_open_24_regular),
  lock(FluentIcons.lock_closed_24_regular),
  settings(FluentIcons.settings_24_regular),
  share(FluentIcons.person_add_24_regular),
  members(FluentIcons.people_24_regular),
  passphrase(FluentIcons.key_24_regular),
  trash(FluentIcons.delete_24_regular),
  leave(FluentIcons.sign_out_24_regular),
  delete(FluentIcons.delete_dismiss_24_regular);

  const SpaceAction(this.icon);

  final IconData icon;

  String label(AppLocalizations l10n) => switch (this) {
    open => l10n.actionOpen,
    chat => l10n.chat,
    unlock => l10n.unlockSpace,
    lock => l10n.lockSpace,
    settings => l10n.spaceSettings,
    share => l10n.actionShare,
    members => l10n.spaceMembers,
    passphrase => l10n.changePassphrase,
    trash => l10n.navigationTrash,
    leave => l10n.leaveSpace,
    delete => l10n.deleteSpace,
  };

  static List<SpaceAction> of(SpaceEntry space, String userId) {
    final owner = space.owner.id == userId;
    return [
      open,
      chat,
      if (space.encrypted) space.locked ? unlock : lock,
      ...owner ? const [settings, share] : const [members],
      if (owner && space.encrypted) passphrase,
      trash,
      owner ? delete : leave,
    ];
  }
}

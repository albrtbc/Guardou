import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/user_summary.dart';
import '../../app/theme/app_tokens.dart';
import '../../core/widgets/user_avatar.dart';
import '../../l10n/generated/app_localizations.dart';
import '../users/user_search_field.dart';
import 'recipients_controller.dart';

class ShareRecipients extends ConsumerWidget {
  const ShareRecipients({super.key, required this.itemId, required this.onError});

  static const _loadingHeight = 56.0;

  final String itemId;
  final Widget Function(VoidCallback onRetry) onError;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final provider = recipientsControllerProvider(itemId);
    final controller = ref.read(provider.notifier);

    return switch (ref.watch(provider)) {
      AsyncData(:final value) => Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          UserSearchField(
            label: l10n.shareAddPeople,
            excluded: {for (final user in value) user.id},
            onSelected: controller.add,
          ),
          SizedBox(height: AppTokens.of(context).spacing / 2),
          if (value.isEmpty)
            ListTile(contentPadding: EdgeInsets.zero, title: Text(l10n.shareNoPeople))
          else
            for (final user in value) _RecipientTile(user: user, onRemove: () => controller.remove(user)),
        ],
      ),
      AsyncError() => onError(() => ref.invalidate(provider)),
      _ => SizedBox(
        height: _loadingHeight,
        child: Center(child: CircularProgressIndicator(semanticsLabel: l10n.loading)),
      ),
    };
  }
}

class _RecipientTile extends StatelessWidget {
  const _RecipientTile({required this.user, required this.onRemove});

  static const _avatarRadius = 18.0;

  final UserSummary user;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) => ListTile(
    contentPadding: EdgeInsets.zero,
    leading: UserAvatar(userId: user.id, name: user.displayName, hasPicture: user.hasPicture, radius: _avatarRadius),
    title: Text(user.displayName, overflow: TextOverflow.ellipsis),
    subtitle: Text(user.email, overflow: TextOverflow.ellipsis),
    trailing: IconButton(
      tooltip: AppLocalizations.of(context).shareRemoveAccess,
      onPressed: onRemove,
      icon: const Icon(FluentIcons.dismiss_24_regular),
    ),
  );
}

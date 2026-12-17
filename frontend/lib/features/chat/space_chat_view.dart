import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';
import 'package:intl/intl.dart';

import '../../api/generated/models/chat_message_entry.dart';
import '../../l10n/generated/app_localizations.dart';
import '../auth/session_controller.dart';
import '../files/dialogs/confirm_dialog.dart';
import '../files/folder_states.dart';
import 'chat_composer.dart';
import 'chat_controller.dart';
import 'chat_message_tile.dart';
import 'chat_typing.dart';

class SpaceChatView extends ConsumerWidget {
  const SpaceChatView({super.key, required this.spaceId});

  final String spaceId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final provider = chatControllerProvider(spaceId);
    final chat = ref.watch(provider);
    final body = switch (chat) {
      AsyncValue(hasValue: true, :final value?) when value.messages.isEmpty => FolderMessage(
        icon: FluentIcons.chat_24_regular,
        title: l10n.chatEmptyTitle,
        message: l10n.chatEmptyMessage,
      ),
      AsyncValue(hasValue: true, :final value?) => _ChatMessageList(spaceId: spaceId, state: value),
      AsyncValue(:final error?) => FolderErrorView(
        isRoot: false,
        error: error,
        onRetry: () => ref.invalidate(provider),
      ),
      _ => Center(child: CircularProgressIndicator(semanticsLabel: l10n.loading)),
    };
    final ready = chat.hasValue;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Expanded(child: body),
        if (ready) _TypingIndicator(spaceId: spaceId),
        if (ready) ChatComposer(spaceId: spaceId),
      ],
    );
  }
}

class _ChatMessageList extends ConsumerWidget {
  const _ChatMessageList({required this.spaceId, required this.state});

  static const _groupWindow = Duration(minutes: 5);

  final String spaceId;
  final ChatState state;

  Future<void> _delete(BuildContext context, WidgetRef ref, ChatMessageEntry message) async {
    final l10n = AppLocalizations.of(context);
    final messenger = ScaffoldMessenger.of(context);
    final confirmed = await showConfirmDialog(
      context,
      title: l10n.chatDeleteTitle,
      message: l10n.chatDeleteBody,
      confirmLabel: l10n.chatDeleteMessage,
    );
    if (!confirmed) {
      return;
    }
    try {
      await ref.read(chatControllerProvider(spaceId).notifier).delete(message.id);
    } on Exception {
      messenger.showSnackBar(SnackBar(content: Text(l10n.genericError)));
    }
  }

  static bool _sameDay(DateTime a, DateTime b) => DateUtils.isSameDay(a.toLocal(), b.toLocal());

  static bool _continues(ChatMessageEntry message, ChatMessageEntry? previous) =>
      previous != null &&
      _sameDay(message.created, previous.created) &&
      previous.sender?.id == message.sender?.id &&
      message.created.difference(previous.created) < _groupWindow;

  static List<Object> _rows(List<ChatMessageEntry> messages) => [
    for (final (index, message) in messages.indexed) ...[
      message,
      if (index + 1 == messages.length || !_sameDay(message.created, messages[index + 1].created)) message.created,
    ],
  ];

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final userId = ref.watch(sessionControllerProvider.select((session) => session.value?.id));
    final messages = state.messages;
    final rows = _rows(messages);
    return ListView.builder(
      reverse: true,
      padding: const EdgeInsets.symmetric(vertical: 8),
      itemCount: rows.length + (state.hasMore ? 1 : 0),
      itemBuilder: (context, index) {
        if (index == rows.length) {
          return Center(
            child: TextButton(
              onPressed: state.loadingMore
                  ? null
                  : () => unawaited(ref.read(chatControllerProvider(spaceId).notifier).loadMore()),
              child: Text(l10n.chatLoadOlder),
            ),
          );
        }
        return switch (rows[index]) {
          final ChatMessageEntry message => ChatMessageTile(
            key: ValueKey(message.id),
            message: message,
            mine: message.sender?.id == userId,
            continued: _continues(message, switch (index + 1 < rows.length ? rows[index + 1] : null) {
              final ChatMessageEntry previous => previous,
              _ => null,
            }),
            onDelete: () => unawaited(_delete(context, ref, message)),
          ),
          final DateTime day => _DaySeparator(day: day),
          _ => const SizedBox.shrink(),
        };
      },
    );
  }
}

class _DaySeparator extends StatelessWidget {
  const _DaySeparator({required this.day});

  final DateTime day;

  String _label(AppLocalizations l10n) {
    final local = DateUtils.dateOnly(day.toLocal());
    return switch (DateUtils.dateOnly(DateTime.now()).difference(local).inDays) {
      0 => l10n.chatToday,
      1 => l10n.chatYesterday,
      _ => DateFormat.yMMMMd(l10n.localeName).format(local),
    };
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Center(
        child: Material(
          color: theme.colorScheme.surfaceContainerHighest,
          borderRadius: BorderRadius.circular(8),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
            child: Text(_label(AppLocalizations.of(context)), style: theme.textTheme.labelMedium),
          ),
        ),
      ),
    );
  }
}

class _TypingIndicator extends ConsumerWidget {
  const _TypingIndicator({required this.spaceId});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final typing = ref.watch(spaceTypingProvider(spaceId));
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 16),
      child: SizedBox(
        height: 18,
        child: Text(
          switch (typing) {
            [] => '',
            [final user] => l10n.chatTypingOne(user.displayName),
            _ => l10n.chatTypingMany(typing.length),
          },
          style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant),
          overflow: TextOverflow.ellipsis,
        ),
      ),
    );
  }

  final String spaceId;
}

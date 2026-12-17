import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/chat_message_entry.dart';
import '../../core/providers/retry.dart';
import '../../core/realtime/realtime_event.dart';
import '../spaces/spaces_controller.dart';
import 'chat_changes.dart';
import 'chat_service.dart';

final chatControllerProvider = AsyncNotifierProvider.autoDispose.family<ChatController, ChatState, String>(
  ChatController.new,
  retry: noRetry,
);

@immutable
class ChatState {
  const ChatState({required this.messages, required this.hasMore, this.loadingMore = false});

  final List<ChatMessageEntry> messages;
  final bool hasMore;
  final bool loadingMore;

  ChatState merged(List<ChatMessageEntry> latest, Set<int> deletedIds) {
    final latestIds = {for (final message in latest) message.id};
    final oldestLatest = latest.lastOrNull?.id;
    final older = messages.where(
      (message) =>
          !latestIds.contains(message.id) &&
          !deletedIds.contains(message.id) &&
          (oldestLatest == null || message.id < oldestLatest),
    );
    return ChatState(messages: [...latest, ...older], hasMore: hasMore, loadingMore: loadingMore);
  }

  ChatState withOlder(List<ChatMessageEntry> older) =>
      ChatState(messages: [...messages, ...older], hasMore: older.length == ChatService.pageSize);

  ChatState withLoadingMore() => ChatState(messages: messages, hasMore: hasMore, loadingMore: true);
}

class ChatController extends AsyncNotifier<ChatState> {
  ChatController(this.spaceId);

  final String spaceId;

  ChatService get _service => ref.read(chatServiceProvider);

  @override
  Future<ChatState> build() async {
    ref.listen(chatChangesProvider, (_, change) {
      if (change != null && change.spaceId == spaceId) {
        unawaited(_apply(change));
      }
    });
    final latest = await _service.page(spaceId);
    unawaited(_markRead());
    return ChatState(messages: latest, hasMore: latest.length == ChatService.pageSize);
  }

  Future<void> loadMore() async {
    final current = state.value;
    if (current == null || !current.hasMore || current.loadingMore) {
      return;
    }
    state = AsyncData(current.withLoadingMore());
    final older = await _service.page(spaceId, before: current.messages.lastOrNull?.id);
    state = AsyncData((state.value ?? current).withOlder(older));
  }

  Future<void> send(String text, List<String> attachmentIds) async {
    final session = ref;
    final message = await _service.send(spaceId, text, attachmentIds);
    if (!session.mounted) {
      return;
    }
    final current = state.value;
    if (current != null) {
      state = AsyncData(current.merged([message], const {}));
    }
  }

  Future<void> delete(int messageId) async {
    await _service.delete(spaceId, messageId);
    _remove({messageId});
  }

  Future<void> _apply(ChatChanged change) async {
    _remove(change.deletedMessageIds);
    if (change.deletedMessageIds.isNotEmpty) {
      return;
    }
    final latest = await _service.page(spaceId);
    final current = state.value;
    if (current != null && ref.mounted) {
      state = AsyncData(current.merged(latest, const {}));
      await _markRead();
    }
  }

  void _remove(Set<int> messageIds) {
    final current = state.value;
    if (current != null && messageIds.isNotEmpty) {
      state = AsyncData(current.merged(const [], messageIds));
    }
  }

  Future<void> _markRead() async {
    await _service.markRead(spaceId);
    if (ref.mounted) {
      ref.invalidate(spacesProvider);
    }
  }
}

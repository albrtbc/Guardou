import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/api_client.dart';
import '../../api/generated/models/chat_message_entry.dart';
import '../../api/generated/models/chat_message_request.dart';
import '../../api/generated/models/item_entry.dart';
import '../../core/api/api_providers.dart';

final chatServiceProvider = Provider<ChatService>((ref) => ChatService(ref.watch(apiClientProvider)));

class ChatService {
  const ChatService(this._api);

  static const pageSize = 50;

  final ApiClient _api;

  Future<List<ChatMessageEntry>> page(String spaceId, {int? before}) =>
      _api.spaceChat.listChatMessages(id: spaceId, before: before, limit: pageSize);

  Future<ChatMessageEntry> send(String spaceId, String text, List<String> attachmentIds) =>
      _api.spaceChat.sendChatMessage(
        id: spaceId,
        body: ChatMessageRequest(text: text, attachmentIds: attachmentIds),
      );

  Future<void> delete(String spaceId, int messageId) =>
      _api.spaceChat.deleteChatMessage(id: spaceId, messageId: messageId);

  Future<void> markRead(String spaceId) => _api.spaceChat.markChatRead(id: spaceId);

  Future<void> typing(String spaceId) => _api.spaceChat.sendChatTyping(id: spaceId);

  Future<ItemEntry> folder(String spaceId) => _api.spaceChat.getChatFolder(id: spaceId);
}

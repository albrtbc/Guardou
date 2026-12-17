import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/api/generated/models/chat_message_entry.dart';
import 'package:guardou/features/chat/chat_controller.dart';

void main() {
  ChatMessageEntry message(int id) =>
      ChatMessageEntry(id: id, sender: null, created: DateTime.utc(2026, 12, 14), text: '$id', attachments: const []);

  List<int> ids(ChatState state) => [for (final message in state.messages) message.id];

  test('merges the latest page over the loaded messages', () {
    final state = ChatState(messages: [message(5), message(4), message(2), message(1)], hasMore: false);

    final merged = state.merged([message(6), message(5), message(3)], const {});

    expect(ids(merged), [6, 5, 3, 2, 1]);
  });

  test('drops the messages that the latest page no longer has', () {
    final state = ChatState(messages: [message(5), message(4), message(3)], hasMore: false);

    expect(ids(state.merged([message(5), message(3)], const {})), [5, 3]);
  });

  test('removes deleted messages', () {
    final state = ChatState(messages: [message(3), message(2), message(1)], hasMore: true);

    final merged = state.merged(const [], {2});

    expect(ids(merged), [3, 1]);
    expect(merged.hasMore, isTrue);
  });

  test('appends older messages and stops at a short page', () {
    final state = ChatState(messages: [message(9)], hasMore: true);

    final older = state.withOlder([message(8)]);

    expect(ids(older), [9, 8]);
    expect(older.hasMore, isFalse);
  });
}

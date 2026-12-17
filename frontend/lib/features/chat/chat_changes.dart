import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/realtime/realtime_event.dart';

final chatChangesProvider = NotifierProvider<ChatChangesController, ChatChanged?>(ChatChangesController.new);

class ChatChangesController extends Notifier<ChatChanged?> {
  @override
  ChatChanged? build() => null;

  void publish(ChatChanged change) => state = change;
}

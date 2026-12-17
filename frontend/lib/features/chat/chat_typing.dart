import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/user_summary.dart';
import '../../core/realtime/realtime_event.dart';

final chatTypingProvider = NotifierProvider<ChatTypingController, Map<String, Map<String, UserSummary>>>(
  ChatTypingController.new,
);

final spaceTypingProvider = Provider.autoDispose.family<List<UserSummary>, String>(
  (ref, spaceId) => [...?ref.watch(chatTypingProvider)[spaceId]?.values],
);

class ChatTypingController extends Notifier<Map<String, Map<String, UserSummary>>> {
  static const visibleFor = Duration(seconds: 5);

  final _timers = <(String, String), Timer>{};

  @override
  Map<String, Map<String, UserSummary>> build() {
    ref.onDispose(() {
      for (final timer in _timers.values) {
        timer.cancel();
      }
    });
    return const {};
  }

  void receive(ChatTyping event) {
    final key = (event.spaceId, event.user.id);
    _timers.remove(key)?.cancel();
    _timers[key] = Timer(visibleFor, () => stop(event.spaceId, event.user.id));
    state = {
      ...state,
      event.spaceId: {...?state[event.spaceId], event.user.id: event.user},
    };
  }

  void stop(String spaceId, String userId) {
    _timers.remove((spaceId, userId))?.cancel();
    final users = {...?state[spaceId]}..remove(userId);
    state = {...state, spaceId: users};
  }
}

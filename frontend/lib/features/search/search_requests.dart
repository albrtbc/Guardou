import 'package:flutter_riverpod/flutter_riverpod.dart';

final searchRequestsProvider = NotifierProvider<SearchRequests, int>(SearchRequests.new);

class SearchRequests extends Notifier<int> {
  @override
  int build() => 0;

  void request() => state++;
}

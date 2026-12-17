import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/item_entry.dart';

@immutable
class ItemClipboard {
  const ItemClipboard({required this.entries, required this.cut});

  final List<ItemEntry> entries;
  final bool cut;

  Set<String> get cutIds => cut ? {for (final entry in entries) entry.id} : const {};
}

final itemClipboardProvider = NotifierProvider<ItemClipboardController, ItemClipboard?>(ItemClipboardController.new);

class ItemClipboardController extends Notifier<ItemClipboard?> {
  @override
  ItemClipboard? build() => null;

  void copy(List<ItemEntry> entries) => state = ItemClipboard(entries: entries, cut: false);

  void cut(List<ItemEntry> entries) => state = ItemClipboard(entries: entries, cut: true);

  void clear() => state = null;
}

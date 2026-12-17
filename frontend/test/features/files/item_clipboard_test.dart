import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/features/files/item_clipboard.dart';

import '../../helpers/test_app.dart';

void main() {
  final entries = [testEntry('a.txt'), testEntry('b.txt')];

  test('marks only cut items', () {
    final container = ProviderContainer();
    addTearDown(container.dispose);
    final clipboard = container.read(itemClipboardProvider.notifier);

    clipboard.copy(entries);
    expect(container.read(itemClipboardProvider)?.cutIds, isEmpty);

    clipboard.cut(entries);
    expect(container.read(itemClipboardProvider)?.cutIds, {'a.txt', 'b.txt'});

    clipboard.clear();
    expect(container.read(itemClipboardProvider), isNull);
  });
}

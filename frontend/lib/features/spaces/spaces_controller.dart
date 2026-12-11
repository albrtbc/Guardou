import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/space_entry.dart';
import '../../core/providers/retry.dart';
import 'spaces_service.dart';

final spacesProvider = FutureProvider.autoDispose<List<SpaceEntry>>(
  (ref) => ref.read(spacesServiceProvider).list(),
  retry: noRetry,
);

final spaceProvider = Provider.autoDispose.family<SpaceEntry?, String>(
  (ref, id) => ref.watch(spacesProvider).value?.where((space) => space.id == id).firstOrNull,
);

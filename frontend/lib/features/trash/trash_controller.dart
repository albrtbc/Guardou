import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/trash_entry.dart';
import '../../core/providers/retry.dart';
import 'trash_service.dart';

final trashControllerProvider = AsyncNotifierProvider.autoDispose.family<TrashController, List<TrashEntry>, String?>(
  TrashController.new,
  retry: noRetry,
);

class TrashController extends AsyncNotifier<List<TrashEntry>> {
  TrashController(this.spaceId);

  final String? spaceId;

  @override
  Future<List<TrashEntry>> build() => ref.read(trashServiceProvider).list(spaceId: spaceId);
}

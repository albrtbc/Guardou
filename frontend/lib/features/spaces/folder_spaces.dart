import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/item_details.dart';
import '../../api/generated/models/item_entry.dart';
import '../../api/generated/models/item_kind.dart';
import 'spaces_controller.dart';

final folderSpacesProvider = NotifierProvider<FolderSpacesController, Map<String, String?>>(FolderSpacesController.new);

final folderSpaceProvider = Provider.autoDispose.family<String?, String>((ref, folderId) {
  final known = ref.watch(folderSpacesProvider);
  if (known.containsKey(folderId)) {
    return known[folderId];
  }
  final spaces = ref.watch(spacesProvider).value ?? const [];
  return spaces.where((space) => space.root.id == folderId).firstOrNull?.id;
});

class FolderSpacesController extends Notifier<Map<String, String?>> {
  @override
  Map<String, String?> build() => const {};

  void record(String folderId, ItemDetails folder) {
    final spaceId = folder.space?.id;
    state = {
      ...state,
      folderId: spaceId,
      folder.entry.id: spaceId,
      for (final ancestor in folder.ancestors) ancestor.id: spaceId,
      for (final child in folder.items ?? const <ItemEntry>[])
        if (child.kind == ItemKind.folder) child.id: spaceId,
    };
  }
}

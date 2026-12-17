import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/conflict_policy.dart';
import '../../api/generated/models/item_entry.dart';
import '../../core/browser/browser_files.dart';
import '../uploads/upload_item.dart';
import '../uploads/upload_queue_controller.dart';
import 'chat_service.dart';

final chatDraftProvider = NotifierProvider.family<ChatDraftController, List<ChatAttachmentDraft>, String>(
  ChatDraftController.new,
);

enum ChatAttachmentStatus { uploading, ready, failed }

@immutable
class ChatAttachmentDraft {
  const ChatAttachmentDraft.uploading(int this.uploadId, this.name)
    : entry = null,
      status = ChatAttachmentStatus.uploading,
      progress = 0;

  ChatAttachmentDraft.ready(ItemEntry this.entry, {this.uploadId})
    : name = entry.name,
      status = ChatAttachmentStatus.ready,
      progress = 1;

  const ChatAttachmentDraft._(this.uploadId, this.name, this.entry, this.status, this.progress);

  final int? uploadId;
  final String name;
  final ItemEntry? entry;
  final ChatAttachmentStatus status;
  final double progress;

  ChatAttachmentDraft _following(UploadItem upload) => switch ((upload.status, upload.entry)) {
    (UploadStatus.completed, final entry?) => ChatAttachmentDraft.ready(entry, uploadId: uploadId),
    (UploadStatus.queued || UploadStatus.uploading || UploadStatus.paused, _) => ChatAttachmentDraft._(
      uploadId,
      name,
      null,
      ChatAttachmentStatus.uploading,
      upload.progress,
    ),
    _ => ChatAttachmentDraft._(uploadId, name, null, ChatAttachmentStatus.failed, upload.progress),
  };
}

class ChatDraftController extends Notifier<List<ChatAttachmentDraft>> {
  ChatDraftController(this.spaceId);

  final String spaceId;

  UploadQueueController get _queue => ref.read(uploadQueueProvider.notifier);

  bool get isUploading => state.any((draft) => draft.status == ChatAttachmentStatus.uploading);

  List<String> get readyIds => [
    for (final draft in state)
      if (draft.entry case final entry?) entry.id,
  ];

  @override
  List<ChatAttachmentDraft> build() {
    ref.listen(uploadQueueProvider, (_, queue) => _follow(queue.items));
    return const [];
  }

  Future<void> upload(List<LocalFile> files) async {
    if (files.isEmpty) {
      return;
    }
    final folder = await ref.read(chatServiceProvider).folder(spaceId);
    final ids = _queue.enqueue(folder.id, files, conflict: ConflictPolicy.rename);
    state = [...state, for (final (index, id) in ids.indexed) ChatAttachmentDraft.uploading(id, files[index].name)];
  }

  void addExisting(List<ItemEntry> entries) {
    final present = readyIds.toSet();
    state = [
      ...state,
      for (final entry in entries)
        if (!present.contains(entry.id)) ChatAttachmentDraft.ready(entry),
    ];
  }

  void remove(ChatAttachmentDraft draft) {
    if (draft case ChatAttachmentDraft(status: ChatAttachmentStatus.uploading, :final uploadId?)) {
      _queue.cancel(uploadId);
    }
    state = [...state]..remove(draft);
  }

  void clear() => state = const [];

  void _follow(List<UploadItem> uploads) {
    if (!isUploading) {
      return;
    }
    final byId = {for (final upload in uploads) upload.id: upload};
    state = [
      for (final draft in state)
        switch (byId[draft.uploadId]) {
          final upload? when draft.status == ChatAttachmentStatus.uploading => draft._following(upload),
          _ => draft,
        },
    ];
  }
}

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/conflict_policy.dart';
import '../../api/generated/models/item_entry.dart';
import '../../core/browser/browser_files.dart';
import '../uploads/upload_item.dart';
import '../uploads/upload_queue_controller.dart';
import 'chat_controller.dart';
import 'chat_service.dart';

final chatDraftProvider = NotifierProvider.family<ChatDraftController, List<ChatAttachmentDraft>, String>(
  ChatDraftController.new,
);

enum ChatAttachmentStatus { uploading, ready, failed }

@immutable
class ChatAttachmentDraft {
  const ChatAttachmentDraft.uploading(this.uploadId, this.name)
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

  bool get hasUnresolved => state.any((draft) => draft.status != ChatAttachmentStatus.ready);

  List<String> get readyIds => {
    for (final draft in state)
      if (draft.entry case final entry?) entry.id,
  }.toList();

  @override
  List<ChatAttachmentDraft> build() {
    ref.listen(uploadQueueProvider, (_, queue) => _follow(queue.items));
    return const [];
  }

  Future<void> upload(List<LocalFile> files) async {
    if (files.isEmpty) {
      return;
    }
    final pending = {for (final file in files) ChatAttachmentDraft.uploading(null, file.name): file};
    state = [...state, ...pending.keys];
    final session = ref;
    final ItemEntry folder;
    try {
      folder = await ref.read(chatServiceProvider).folder(spaceId);
    } on Exception {
      if (session.mounted) {
        state = [
          for (final draft in state)
            pending.containsKey(draft)
                ? ChatAttachmentDraft._(null, draft.name, null, ChatAttachmentStatus.failed, 0)
                : draft,
        ];
      }
      return;
    }
    if (!session.mounted) {
      return;
    }
    final retained = state.where(pending.containsKey).toList();
    if (retained.isEmpty) {
      return;
    }
    final ids = _queue.enqueue(folder.id, [
      for (final draft in retained) pending[draft]!,
    ], conflict: ConflictPolicy.rename);
    final queued = {
      for (final (index, id) in ids.indexed) retained[index]: ChatAttachmentDraft.uploading(id, retained[index].name),
    };
    state = [for (final draft in state) queued[draft] ?? draft];
  }

  void addExisting(List<ItemEntry> entries) {
    final present = readyIds.toSet();
    state = [
      ...state,
      for (final entry in entries)
        if (present.add(entry.id)) ChatAttachmentDraft.ready(entry),
    ];
  }

  void remove(ChatAttachmentDraft draft) {
    state = [
      for (final item in state)
        if (draft.uploadId == null ? item != draft : item.uploadId != draft.uploadId) item,
    ];
    if (draft case ChatAttachmentDraft(status: ChatAttachmentStatus.uploading, :final uploadId?)) {
      _queue.cancel(uploadId);
    }
  }

  Future<void> send(String text) async {
    final session = ref;
    final submitted = Set<ChatAttachmentDraft>.identity()..addAll(state);
    await session.read(chatControllerProvider(spaceId).notifier).send(text, readyIds);
    if (session.mounted && submitted.isNotEmpty) {
      state = [
        for (final draft in state)
          if (!submitted.contains(draft)) draft,
      ];
    }
  }

  void _follow(List<UploadItem> uploads) {
    if (!hasUnresolved) {
      return;
    }
    final byId = {for (final upload in uploads) upload.id: upload};
    state = [
      for (final draft in state)
        switch (byId[draft.uploadId]) {
          final upload? when draft.status != ChatAttachmentStatus.ready => draft._following(upload),
          _ => draft,
        },
    ];
  }
}

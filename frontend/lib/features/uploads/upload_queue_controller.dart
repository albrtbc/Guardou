import 'dart:async';
import 'dart:math';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/conflict_policy.dart';
import '../../api/generated/models/item_entry.dart';
import '../../core/api/api_problem.dart';
import '../../core/browser/browser_files.dart';
import '../../core/browser/browser_unload_guard.dart';
import '../files/conflict_session.dart';
import '../configuration/configuration_controller.dart';
import '../files/file_views.dart';
import '../preferences/preference_choices.dart';
import '../preferences/preferences_controller.dart';
import 'transfer_rate.dart';
import 'upload_item.dart';
import 'uploads_service.dart';

final uploadQueueProvider = NotifierProvider<UploadQueueController, UploadQueueState>(UploadQueueController.new);

class UploadQueueController extends Notifier<UploadQueueState> {
  static const _bytesPerMegabyte = 1024 * 1024;
  static const _refreshDelay = Duration(seconds: 1);
  static const _notFound = 404;

  final _jobs = <int, _UploadJob>{};
  final _conflicts = <UploadConflictRequest>[];
  int _nextId = 0;
  Timer? _refresh;

  UploadsService get _service => ref.read(uploadsServiceProvider);

  @override
  UploadQueueState build() {
    final guard = ref.read(browserUnloadGuardProvider);
    listenSelf((previous, next) {
      if (previous?.isActive != next.isActive) {
        guard.warn(enabled: next.isActive);
      }
    });
    ref.onDispose(() {
      for (final job in _jobs.values) {
        job.run?.stop();
      }
      _jobs.clear();
      for (final conflict in _conflicts) {
        conflict.resolve(null);
      }
      _conflicts.clear();
      _refresh?.cancel();
      _refresh = null;
      guard.warn(enabled: false);
    });
    return const UploadQueueState();
  }

  List<int> enqueue(String folderId, List<LocalFile> files, {ConflictPolicy? conflict}) {
    final remembered = conflict ?? ref.read(preferencesControllerProvider).value?.uploadConflictPolicy.policy;
    final session = ref;
    final batch = ConflictSession(
      (name) => session.mounted ? _askConflict(name) : Future.value(null),
      remembered: remembered,
    );
    final jobs = [for (final file in files) _UploadJob(_nextId++, file, folderId, batch)];
    _jobs.addAll({for (final job in jobs) job.id: job});
    state = state.withItems([
      ...state.items,
      for (final job in jobs) UploadItem(id: job.id, name: job.file.name, size: job.file.size),
    ]);
    _pump();
    return [for (final job in jobs) job.id];
  }

  void pause(int id) {
    _jobs[id]?.run?.stop();
    _update(id, (item) => item.paused());
    _pump();
  }

  void resume(int id) {
    _update(id, (item) => item.queued());
    _pump();
  }

  void cancel(int id) {
    final job = _jobs[id];
    if (job == null) {
      return;
    }
    job.run?.stop();
    _update(id, (item) => item.cancelled());
    _forgetSession(job);
    _pump();
  }

  void cancelAll() {
    for (final item in state.items.where((item) => item.status.isPending)) {
      cancel(item.id);
    }
  }

  void clear() {
    final finished = {
      for (final item in state.items)
        if (!item.status.isPending) item.id,
    };
    for (final id in finished) {
      final job = _jobs[id];
      if (job != null) {
        _forgetSession(job);
      }
    }
    _jobs.removeWhere((id, _) => finished.contains(id));
    state = state.withItems([
      for (final item in state.items)
        if (!finished.contains(item.id)) item,
    ]);
  }

  void resolveConflict(ConflictDecision? decision) {
    _conflicts.removeAt(0).resolve(decision);
    state = state.withConflict(_conflicts.firstOrNull);
  }

  Future<ConflictDecision?> _askConflict(String name) {
    final request = UploadConflictRequest(name);
    _conflicts.add(request);
    state = state.withConflict(_conflicts.first);
    return request.decision;
  }

  void _pump() {
    final limit = ref.read(configurationControllerProvider).value?.uploadConcurrency ?? 1;
    var running = state.items.where((item) => item.status == UploadStatus.uploading).length;
    for (final item in state.items.where((item) => item.status == UploadStatus.queued).toList()) {
      if (running >= limit) {
        return;
      }
      running++;
      final job = _jobs[item.id];
      if (job != null) {
        unawaited(_run(job));
      }
    }
  }

  Future<void> _run(_UploadJob job) async {
    _update(job.id, (item) => item.started());
    final run = job.run = _UploadRun();
    try {
      final resuming = job.sessionId != null;
      final sessionId = job.sessionId ??= await _startSession(job);
      if (!_isUploading(job)) {
        _forgetSessionIfCancelled(job);
        return;
      }
      if (sessionId == null) {
        _update(job.id, (item) => _unplaced(job, item));
        return;
      }
      final offset = resuming ? await _service.offset(sessionId) : 0;
      if (run.isStopped || !await _send(job, run, sessionId, offset) || run.isStopped) {
        _forgetSessionIfCancelled(job);
        return;
      }
      final entry = await _complete(job, sessionId);
      if (!_current(job)) {
        return;
      }
      if (entry == null) {
        _forgetSession(job);
      }
      job.sessionId = null;
      _update(job.id, (item) => entry == null ? _unplaced(job, item) : item.completed(entry));
      _scheduleRefresh();
    } on Object catch (error) {
      _fail(job, error);
    } finally {
      if (job.run == run) {
        job.run = null;
      }
      if (_current(job)) {
        _pump();
      }
    }
  }

  Future<String?> _startSession(_UploadJob job) => job.batch.run<String?>(job.file.name, (policy) async {
    if (!_current(job)) {
      return null;
    }
    final id = await _service.start(job.folderId, job.file, policy);
    job.policy = policy;
    return id;
  });

  Future<bool> _send(_UploadJob job, _UploadRun run, String sessionId, int offset) async {
    final configuration = await ref.read(configurationControllerProvider.future);
    final chunkSize = configuration.uploadChunkSizeMb * _bytesPerMegabyte;
    final rate = TransferRate(offset);
    for (var start = offset; start < job.file.size; start += chunkSize) {
      if (run.isStopped) {
        return false;
      }
      final end = min(start + chunkSize, job.file.size);
      final chunk = await job.file.readRange(start, end);
      if (run.isStopped) {
        return false;
      }
      await _service.append(
        sessionId,
        start,
        chunk,
        cancelToken: run.nextChunk(),
        onProgress: (count, _) => _progress(job, start + count, rate),
      );
    }
    return true;
  }

  Future<ItemEntry?> _complete(_UploadJob job, String sessionId) async {
    try {
      return await _service.complete(sessionId, job.policy);
    } on DioException catch (error) {
      if (!ConflictSession.isConflict(error)) {
        rethrow;
      }
    }
    return job.batch.run<ItemEntry?>(
      job.file.name,
      (policy) async => _current(job) ? await _service.complete(sessionId, policy) : null,
    );
  }

  UploadItem _unplaced(_UploadJob job, UploadItem item) => job.batch.cancelled ? item.cancelled() : item.skipped();

  void _progress(_UploadJob job, int sent, TransferRate rate) {
    final bytesPerSecond = rate.record(sent);
    if (bytesPerSecond != null && _isUploading(job)) {
      _update(job.id, (item) => item.progressed(sent, bytesPerSecond));
    }
  }

  void _fail(_UploadJob job, Object error) {
    if (!_isUploading(job)) {
      return;
    }
    if (error case DioException(error: ApiProblem(status: _notFound))) {
      job.sessionId = null;
    }
    _update(job.id, (item) => item.failed(_failureOf(error)));
  }

  UploadFailure _failureOf(Object error) => switch (error) {
    DioException(error: ApiProblem(:final codes)) when codes.contains(ConflictSession.uploadInProgressCode) =>
      UploadFailure.uploadInProgress,
    DioException(error: ApiProblem(isQuotaExceeded: true)) => UploadFailure.quotaExceeded,
    DioException(error: ApiProblem(isFileTooLarge: true)) => UploadFailure.fileTooLarge,
    DioException(error: ApiProblem(isStorageFull: true)) => UploadFailure.storageFull,
    DioException(error: ApiProblem(isTooManyUploads: true)) => UploadFailure.tooManyUploads,
    _ => UploadFailure.other,
  };

  void _forgetSessionIfCancelled(_UploadJob job) {
    if (_statusOf(job) == UploadStatus.cancelled) {
      _forgetSession(job);
    }
  }

  void _forgetSession(_UploadJob job) {
    final sessionId = job.sessionId;
    job.sessionId = null;
    if (sessionId != null) {
      unawaited(_service.cancel(sessionId).catchError((Object _) {}));
    }
  }

  void _scheduleRefresh() => _refresh ??= Timer(_refreshDelay, () {
    _refresh = null;
    refreshFileViews(ref.invalidate);
  });

  bool _isUploading(_UploadJob job) => _statusOf(job) == UploadStatus.uploading;

  bool _current(_UploadJob job) => _jobs[job.id] == job;

  UploadStatus? _statusOf(_UploadJob job) =>
      _current(job) ? state.items.where((item) => item.id == job.id).firstOrNull?.status : null;

  void _update(int id, UploadItem Function(UploadItem item) change) =>
      state = state.withItems([for (final item in state.items) item.id == id ? change(item) : item]);
}

class _UploadJob {
  _UploadJob(this.id, this.file, this.folderId, this.batch);

  final int id;
  final LocalFile file;
  final String folderId;
  final ConflictSession batch;
  String? sessionId;
  ConflictPolicy policy = ConflictPolicy.fail;
  _UploadRun? run;
}

class _UploadRun {
  CancelToken? _chunk;
  bool _stopped = false;

  bool get isStopped => _stopped;

  CancelToken nextChunk() => _chunk = CancelToken();

  void stop() {
    _stopped = true;
    _chunk?.cancel();
  }
}

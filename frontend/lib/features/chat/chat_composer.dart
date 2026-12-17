import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../core/browser/browser_files.dart';
import '../../l10n/generated/app_localizations.dart';
import '../files/item_actions_menu.dart';
import '../spaces/spaces_controller.dart';
import 'chat_controller.dart';
import 'chat_draft_controller.dart';
import 'chat_message_rule.dart';
import 'chat_service.dart';
import 'space_file_picker.dart';

enum _AttachSource { upload, space }

class ChatComposer extends ConsumerStatefulWidget {
  const ChatComposer({super.key, required this.spaceId});

  static const typingInterval = Duration(seconds: 3);

  final String spaceId;

  @override
  ConsumerState<ChatComposer> createState() => _ChatComposerState();
}

class _ChatComposerState extends ConsumerState<ChatComposer> {
  final _text = TextEditingController();
  late final _focus = FocusNode(onKeyEvent: _onKey);
  DateTime? _lastTyping;
  bool _sending = false;

  ChatDraftController get _draft => ref.read(chatDraftProvider(widget.spaceId).notifier);

  @override
  void dispose() {
    _text.dispose();
    _focus.dispose();
    super.dispose();
  }

  KeyEventResult _onKey(FocusNode _, KeyEvent event) {
    final submits =
        event is KeyDownEvent &&
        event.logicalKey == LogicalKeyboardKey.enter &&
        !HardwareKeyboard.instance.isShiftPressed;
    if (!submits) {
      return KeyEventResult.ignored;
    }
    unawaited(_send());
    return KeyEventResult.handled;
  }

  void _onChanged(String _) {
    final now = DateTime.now();
    if (_lastTyping case final last? when now.difference(last) < ChatComposer.typingInterval) {
      return;
    }
    _lastTyping = now;
    unawaited(ref.read(chatServiceProvider).typing(widget.spaceId).catchError((Object _) {}));
    setState(() {});
  }

  bool get _canSend => !_sending && !_draft.isUploading && (_text.text.trim().isNotEmpty || _draft.readyIds.isNotEmpty);

  Future<void> _send() async {
    if (!_canSend) {
      return;
    }
    setState(() => _sending = true);
    try {
      await ref.read(chatControllerProvider(widget.spaceId).notifier).send(_text.text, _draft.readyIds);
      _text.clear();
      _draft.clear();
      _lastTyping = null;
    } on Exception {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(AppLocalizations.of(context).chatSendError)));
      }
    } finally {
      if (mounted) {
        setState(() => _sending = false);
        _focus.requestFocus();
      }
    }
  }

  Future<void> _attach(Offset position) async {
    final l10n = AppLocalizations.of(context);
    final browser = ref.read(browserFilesProvider);
    final root = ref.read(spaceProvider(widget.spaceId))?.root.id;
    final source = await showActionsMenu(
      context,
      position: position,
      actions: [
        MenuAction(value: _AttachSource.upload, icon: FluentIcons.arrow_upload_24_regular, label: l10n.chatUploadFiles),
        MenuAction(
          value: _AttachSource.space,
          icon: FluentIcons.folder_24_regular,
          label: l10n.chatAddFromSpace,
          enabled: root != null,
        ),
      ],
    );
    if (!mounted) {
      return;
    }
    switch (source) {
      case _AttachSource.upload:
        await _draft.upload(await browser.pickFiles());
      case _AttachSource.space when root != null:
        if (await showSpaceFilePicker(context, rootFolderId: root) case final files?) {
          _draft.addExisting(files);
        }
      case _:
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final drafts = ref.watch(chatDraftProvider(widget.spaceId));
    final remaining = ChatMessageRule.maximumAttachments - drafts.length;
    return Padding(
      padding: const EdgeInsets.fromLTRB(8, 4, 8, 8),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (drafts.isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(bottom: 4),
              child: Wrap(
                spacing: 4,
                runSpacing: 4,
                children: [for (final draft in drafts) _DraftChip(draft: draft, onRemove: () => _draft.remove(draft))],
              ),
            ),
          Row(
            crossAxisAlignment: CrossAxisAlignment.end,
            children: [
              Builder(
                builder: (anchor) => IconButton(
                  tooltip: l10n.chatAttach,
                  onPressed: remaining > 0 ? () => unawaited(_attach(anchorPosition(anchor))) : null,
                  icon: const Icon(FluentIcons.attach_24_regular),
                ),
              ),
              Expanded(
                child: TextField(
                  controller: _text,
                  focusNode: _focus,
                  minLines: 1,
                  maxLines: 6,
                  maxLength: ChatMessageRule.maximumLength,
                  buildCounter: (_, {required currentLength, required isFocused, required maxLength}) => null,
                  keyboardType: TextInputType.multiline,
                  textInputAction: TextInputAction.newline,
                  onChanged: _onChanged,
                  decoration: InputDecoration(
                    hintText: l10n.chatMessageHint,
                    isDense: true,
                    border: const OutlineInputBorder(borderRadius: BorderRadius.all(Radius.circular(24))),
                  ),
                ),
              ),
              IconButton(
                tooltip: l10n.chatSend,
                onPressed: _canSend ? () => unawaited(_send()) : null,
                icon: const Icon(FluentIcons.send_24_regular),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

class _DraftChip extends StatelessWidget {
  const _DraftChip({required this.draft, required this.onRemove});

  final ChatAttachmentDraft draft;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final failed = draft.status == ChatAttachmentStatus.failed;
    return Tooltip(
      message: failed ? l10n.chatUploadFailed(draft.name) : draft.name,
      child: InputChip(
        avatar: switch (draft.status) {
          ChatAttachmentStatus.uploading => SizedBox.square(
            dimension: 16,
            child: CircularProgressIndicator(strokeWidth: 2, value: draft.progress == 0 ? null : draft.progress),
          ),
          ChatAttachmentStatus.ready => const Icon(FluentIcons.document_24_regular, size: 16),
          ChatAttachmentStatus.failed => Icon(
            FluentIcons.error_circle_24_regular,
            size: 16,
            color: Theme.of(context).colorScheme.error,
          ),
        },
        label: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 160),
          child: Text(draft.name, overflow: TextOverflow.ellipsis),
        ),
        deleteButtonTooltipMessage: l10n.chatRemoveAttachment(draft.name),
        onDeleted: onRemove,
      ),
    );
  }
}

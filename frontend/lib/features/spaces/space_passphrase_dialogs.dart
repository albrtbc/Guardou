import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/space_entry.dart';
import '../../core/api/api_problem.dart';
import '../../l10n/generated/app_localizations.dart';
import '../settings/settings_section.dart';
import 'space_passphrase_fields.dart';
import 'spaces_service.dart';

Future<bool> showUnlockSpaceDialog(BuildContext context, {required String spaceId, required String name}) async =>
    await showDialog<bool>(
      context: context,
      builder: (_) => _PassphraseDialog(
        title: AppLocalizations.of(context).unlockSpaceTitle(name),
        confirmLabel: AppLocalizations.of(context).unlockSpace,
        changesPassphrase: false,
        submit: (spaces, passphrase, _) => spaces.unlock(spaceId, passphrase),
      ),
    ) ??
    false;

Future<bool> showChangePassphraseDialog(BuildContext context, SpaceEntry space) async =>
    await showDialog<bool>(
      context: context,
      builder: (_) => _PassphraseDialog(
        title: AppLocalizations.of(context).changePassphrase,
        confirmLabel: AppLocalizations.of(context).save,
        changesPassphrase: true,
        submit: (spaces, passphrase, newPassphrase) => spaces.changePassphrase(space.id, passphrase, newPassphrase),
      ),
    ) ??
    false;

typedef _PassphraseSubmit = Future<void> Function(SpacesService spaces, String passphrase, String newPassphrase);

class _PassphraseDialog extends ConsumerStatefulWidget {
  const _PassphraseDialog({
    required this.title,
    required this.confirmLabel,
    required this.changesPassphrase,
    required this.submit,
  });

  static const _width = 400.0;

  final String title;
  final String confirmLabel;
  final bool changesPassphrase;
  final _PassphraseSubmit submit;

  @override
  ConsumerState<_PassphraseDialog> createState() => _PassphraseDialogState();
}

class _PassphraseDialogState extends ConsumerState<_PassphraseDialog> {
  final _formKey = GlobalKey<FormState>();
  final _passphrase = TextEditingController();
  final _newPassphrase = TextEditingController();
  String? _error;
  bool _busy = false;

  @override
  void dispose() {
    _passphrase.dispose();
    _newPassphrase.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_busy || !(_formKey.currentState?.validate() ?? false)) {
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.submit(ref.read(spacesServiceProvider), _passphrase.text, _newPassphrase.text);
      if (mounted) {
        Navigator.of(context).pop(true);
      }
    } on DioException catch (error) {
      if (mounted) {
        setState(() => _error = _messageOf(AppLocalizations.of(context), error));
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  String _messageOf(AppLocalizations l10n, DioException error) => switch (error.error) {
    ApiProblem(isWrongPassphrase: true) => l10n.wrongPassphrase,
    ApiProblem(isRateLimited: true) => l10n.rateLimited,
    _ => l10n.genericError,
  };

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return AlertDialog(
      title: Text(widget.title),
      scrollable: true,
      content: SizedBox(
        width: _PassphraseDialog._width,
        child: Form(
          key: _formKey,
          child: AutofillGroup(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                SettingsTextField(
                  key: const ValueKey('space-current-passphrase'),
                  label: l10n.passphrase,
                  required: true,
                  obscureText: true,
                  controller: _passphrase,
                  autofillHints: const [AutofillHints.password],
                  validator: (value) => (value?.isEmpty ?? true) ? l10n.passphraseTooShort : null,
                  textInputAction: widget.changesPassphrase ? TextInputAction.next : TextInputAction.done,
                  onFieldSubmitted: widget.changesPassphrase ? null : (_) => _submit(),
                ),
                if (widget.changesPassphrase)
                  NewPassphraseFields(label: l10n.newPassphrase, controller: _newPassphrase, onSubmitted: _submit),
                if (_error case final error?)
                  Padding(
                    padding: const EdgeInsets.only(top: 12),
                    child: Text(error, style: TextStyle(color: theme.colorScheme.error)),
                  ),
              ],
            ),
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text(l10n.cancel)),
        FilledButton(onPressed: _busy ? null : _submit, child: Text(widget.confirmLabel)),
      ],
    );
  }
}

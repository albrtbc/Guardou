import 'package:flutter/material.dart';

import '../../l10n/generated/app_localizations.dart';
import '../settings/settings_section.dart';

class SpacePassphraseRule {
  const SpacePassphraseRule._();

  static const minimumLength = 8;
  static const maximumLength = 1024;

  static String? validate(AppLocalizations l10n, String? value) {
    final length = value?.length ?? 0;
    return length < minimumLength || length > maximumLength ? l10n.passphraseTooShort : null;
  }
}

class NewPassphraseFields extends StatefulWidget {
  const NewPassphraseFields({super.key, required this.label, required this.controller, required this.onSubmitted});

  final String label;
  final TextEditingController controller;
  final VoidCallback onSubmitted;

  @override
  State<NewPassphraseFields> createState() => _NewPassphraseFieldsState();
}

class _NewPassphraseFieldsState extends State<NewPassphraseFields> {
  final _confirmation = TextEditingController();

  @override
  void dispose() {
    _confirmation.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SettingsTextField(
          key: const ValueKey('space-passphrase'),
          label: widget.label,
          required: true,
          obscureText: true,
          controller: widget.controller,
          autofillHints: const [AutofillHints.newPassword],
          validator: (value) => SpacePassphraseRule.validate(l10n, value),
          textInputAction: TextInputAction.next,
        ),
        SettingsTextField(
          key: const ValueKey('space-passphrase-confirmation'),
          label: l10n.confirmPassphrase,
          description: l10n.passphraseLossWarning,
          required: true,
          obscureText: true,
          controller: _confirmation,
          autofillHints: const [AutofillHints.newPassword],
          validator: (value) => value == widget.controller.text ? null : l10n.passphraseMismatch,
          textInputAction: TextInputAction.done,
          onFieldSubmitted: (_) => widget.onSubmitted(),
        ),
      ],
    );
  }
}

import 'package:flutter/material.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/space_entry.dart';
import '../../api/generated/models/space_request.dart';
import '../../app/theme/space_colors.dart';
import '../../l10n/generated/app_localizations.dart';
import '../settings/settings_section.dart';
import 'space_icons.dart';

Future<SpaceRequest?> showSpaceDialog(BuildContext context, {SpaceEntry? space}) => showDialog<SpaceRequest>(
  context: context,
  builder: (_) => _SpaceDialog(space: space),
);

class _SpaceDialog extends StatefulWidget {
  const _SpaceDialog({required this.space});

  static const maximumNameLength = 100;
  static const _width = 400.0;

  final SpaceEntry? space;

  @override
  State<_SpaceDialog> createState() => _SpaceDialogState();
}

class _SpaceDialogState extends State<_SpaceDialog> {
  final _formKey = GlobalKey<FormState>();
  late final _name = TextEditingController(text: widget.space?.name ?? '');
  late String _icon = widget.space?.icon ?? SpaceIcons.defaultName;
  late String _color = widget.space?.color ?? SpaceColors.defaultName;

  bool get _isNew => widget.space == null;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  String? _validateName(AppLocalizations l10n, String? value) {
    final name = value?.trim() ?? '';
    return name.isEmpty || name.length > _SpaceDialog.maximumNameLength ? l10n.spaceNameInvalid : null;
  }

  void _submit() {
    if (_formKey.currentState?.validate() ?? false) {
      Navigator.of(context).pop(SpaceRequest(name: _name.text.trim(), icon: _icon, color: _color));
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return AlertDialog(
      title: Text(_isNew ? l10n.newSpace : l10n.editSpace),
      scrollable: true,
      content: SizedBox(
        width: _SpaceDialog._width,
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              SettingsTextField(
                label: l10n.spaceName,
                required: true,
                controller: _name,
                validator: (value) => _validateName(l10n, value),
                textInputAction: TextInputAction.done,
                onFieldSubmitted: (_) => _submit(),
              ),
              SettingsField(
                label: l10n.spaceColor,
                child: SpaceColorPicker(selected: _color, onSelected: (color) => setState(() => _color = color)),
              ),
              SettingsField(
                label: l10n.spaceIcon,
                child: SpaceIconPicker(
                  selected: _icon,
                  color: _color,
                  onSelected: (icon) => setState(() => _icon = icon),
                ),
              ),
            ],
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(l10n.cancel)),
        FilledButton(onPressed: _submit, child: Text(_isNew ? l10n.create : l10n.save)),
      ],
    );
  }
}

class SpaceColorPicker extends StatelessWidget {
  const SpaceColorPicker({super.key, required this.selected, required this.onSelected});

  static const _size = 32.0;

  final String selected;
  final ValueChanged<String> onSelected;

  @override
  Widget build(BuildContext context) {
    final colors = SpaceColors.on(context);
    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        for (final name in SpaceColors.hues.keys)
          InkResponse(
            key: ValueKey('space-color-$name'),
            onTap: () => onSelected(name),
            radius: _size / 2,
            child: CircleAvatar(
              radius: _size / 2,
              backgroundColor: colors.of(name),
              foregroundColor: Theme.of(context).colorScheme.surface,
              child: name == selected ? const Icon(FluentIcons.checkmark_24_regular, size: 18) : null,
            ),
          ),
      ],
    );
  }
}

class SpaceIconPicker extends StatelessWidget {
  const SpaceIconPicker({super.key, required this.selected, required this.color, required this.onSelected});

  final String selected;
  final String color;
  final ValueChanged<String> onSelected;

  @override
  Widget build(BuildContext context) => Wrap(
    spacing: 4,
    runSpacing: 4,
    children: [
      for (final name in SpaceIcons.all.keys)
        IconButton(
          key: ValueKey('space-icon-$name'),
          isSelected: name == selected,
          style: IconButton.styleFrom(
            backgroundColor: name == selected ? Theme.of(context).colorScheme.secondaryContainer : null,
          ),
          onPressed: () => onSelected(name),
          icon: name == selected ? SpaceIcon(icon: name, color: color) : Icon(SpaceIcons.of(name)),
        ),
    ],
  );
}

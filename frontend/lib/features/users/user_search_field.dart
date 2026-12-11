import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../api/generated/models/user_summary.dart';
import '../../core/widgets/user_avatar.dart';
import '../shares/shares_service.dart';

class UserSearchField extends ConsumerStatefulWidget {
  const UserSearchField({super.key, required this.label, required this.excluded, required this.onSelected});

  final String label;
  final Set<String> excluded;
  final ValueChanged<UserSummary> onSelected;

  @override
  ConsumerState<UserSearchField> createState() => _UserSearchFieldState();
}

class _UserSearchFieldState extends ConsumerState<UserSearchField> {
  static const _optionsMaxHeight = 240.0;
  static const _avatarRadius = 16.0;

  final _text = TextEditingController();
  final _focus = FocusNode();

  @override
  void dispose() {
    _text.dispose();
    _focus.dispose();
    super.dispose();
  }

  Future<Iterable<UserSummary>> _options(TextEditingValue value) async {
    final query = value.text.trim();
    if (query.isEmpty) {
      return const [];
    }
    final users = await ref.read(sharesServiceProvider).searchUsers(query);
    return users.where((user) => !widget.excluded.contains(user.id));
  }

  void _select(UserSummary user) {
    _text.clear();
    widget.onSelected(user);
  }

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) => RawAutocomplete<UserSummary>(
        textEditingController: _text,
        focusNode: _focus,
        displayStringForOption: (user) => user.displayName,
        optionsBuilder: _options,
        onSelected: _select,
        fieldViewBuilder: (context, controller, focusNode, onSubmitted) => TextField(
          controller: controller,
          focusNode: focusNode,
          onSubmitted: (_) => onSubmitted(),
          decoration: InputDecoration(
            labelText: widget.label,
            prefixIcon: const Icon(FluentIcons.person_add_24_regular),
          ),
        ),
        optionsViewBuilder: (context, onSelected, options) => Align(
          alignment: AlignmentDirectional.topStart,
          child: Material(
            elevation: 4,
            borderRadius: BorderRadius.circular(8),
            child: ConstrainedBox(
              constraints: BoxConstraints(maxHeight: _optionsMaxHeight, maxWidth: constraints.maxWidth),
              child: ListView(
                padding: EdgeInsets.zero,
                shrinkWrap: true,
                children: [
                  for (final user in options)
                    ListTile(
                      leading: UserAvatar(
                        userId: user.id,
                        name: user.displayName,
                        hasPicture: user.hasPicture,
                        radius: _avatarRadius,
                      ),
                      title: Text(user.displayName, overflow: TextOverflow.ellipsis),
                      subtitle: Text(user.email, overflow: TextOverflow.ellipsis),
                      onTap: () => onSelected(user),
                    ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

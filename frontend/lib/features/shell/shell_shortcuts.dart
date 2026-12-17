import 'dart:async';

import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/router/routes.dart';
import '../search/search_requests.dart';
import '../shortcuts/app_command.dart';
import '../shortcuts/shortcuts_dialog.dart';

class ShellShortcuts extends ConsumerWidget {
  const ShellShortcuts({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return CommandShortcuts(
      handlers: {
        AppCommand.search: ref.read(searchRequestsProvider.notifier).request,
        AppCommand.settings: () => context.go(Routes.accountSettings),
        AppCommand.help: () => unawaited(showShortcutsDialog(context)),
      },
      child: FocusScope(autofocus: true, child: child),
    );
  }
}

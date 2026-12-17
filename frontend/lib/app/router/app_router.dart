import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../features/admin/admin_shell.dart';
import '../../features/auth/login_page.dart';
import '../../features/auth/password_change_page.dart';
import '../../features/auth/register_page.dart';
import '../../features/auth/session_controller.dart';
import '../../features/chat/space_chat_page.dart';
import '../../features/configuration/configuration_controller.dart';
import '../../features/errors/error_page.dart';
import '../../features/errors/loading_page.dart';
import '../../features/files/file_route_page.dart';
import '../../features/files/folder_page.dart';
import '../../features/preferences/preference_choices.dart';
import '../../features/preferences/preferences_controller.dart';
import '../../features/preferences/preferences_page.dart';
import '../../features/suggested/suggested_page.dart';
import '../../features/settings/settings_page.dart';
import '../../features/shares/shared_folder_page.dart';
import '../../features/shares/shared_link_page.dart';
import '../../features/shares/shared_viewer_page.dart';
import '../../features/shares/shared_with_me_page.dart';
import '../../features/starred/starred_page.dart';
import '../../features/shell/adaptive_shell.dart';
import '../../features/spaces/spaces_page.dart';
import '../../features/tasks/tasks_page.dart';
import '../../features/trash/trash_page.dart';
import '../../features/users/users_page.dart';
import '../../features/viewer/viewer_page.dart';
import 'redirect_guard.dart';
import 'routes.dart';

final appRouterProvider = Provider<GoRouter>((ref) {
  final refresh = ValueNotifier(0);
  void notify(Object? _, Object? _) => refresh.value++;
  ref.listen(configurationControllerProvider, notify);
  ref.listen(sessionControllerProvider, notify);

  String? adminOnly(BuildContext _, GoRouterState _) =>
      ref.read(sessionControllerProvider).value?.isAdmin ?? false ? null : Routes.forbidden;

  final router = GoRouter(
    initialLocation: Routes.root,
    refreshListenable: refresh,
    redirect: (context, state) => resolveRedirect(
      configuration: ref.read(configurationControllerProvider),
      session: ref.read(sessionControllerProvider),
      registrationOpen: ref.read(configurationControllerProvider).value?.registrationOpen ?? false,
      signUpOpen: ref.read(configurationControllerProvider).value?.signupOpen ?? false,
      passwordChangeRequired: ref.read(sessionControllerProvider).value?.passwordChangeRequired ?? false,
      location: state.uri,
    ),
    errorBuilder: (context, state) => const ErrorPage(kind: ErrorKind.notFound),
    routes: [
      GoRoute(path: Routes.root, redirect: (_, _) => _startPageOf(ref)),
      GoRoute(path: Routes.loading, builder: (_, _) => const LoadingPage()),
      GoRoute(
        path: Routes.login,
        builder: (_, state) => LoginPage(
          redirect: state.uri.queryParameters[Routes.redirectParameter],
          oidcError: state.uri.queryParameters[Routes.oidcErrorParameter],
        ),
      ),
      GoRoute(
        path: Routes.register,
        builder: (_, _) => const RegisterPage(kind: RegistrationKind.firstAdministrator),
      ),
      GoRoute(
        path: Routes.signUp,
        builder: (_, _) => const RegisterPage(kind: RegistrationKind.signUp),
      ),
      GoRoute(path: Routes.passwordChange, builder: (_, _) => const PasswordChangePage()),
      GoRoute(
        path: Routes.forbidden,
        builder: (_, _) => const ErrorPage(kind: ErrorKind.forbidden),
      ),
      GoRoute(
        path: Routes.serverError,
        builder: (_, _) => const ErrorPage(kind: ErrorKind.serverError),
      ),
      GoRoute(
        path: '${Routes.view}/:${Routes.idParameter}',
        builder: (_, state) {
          final id = state.pathParameters[Routes.idParameter] ?? '';
          return ViewerPage(
            key: ValueKey(id),
            fileId: id,
            back: Routes.localPath(state.uri.queryParameters[Routes.backParameter]),
          );
        },
      ),
      GoRoute(
        path: '${Routes.sharedLink}/:${Routes.tokenParameter}',
        builder: (_, state) {
          final token = state.pathParameters[Routes.tokenParameter] ?? '';
          return SharedLinkPage(key: ValueKey(token), token: token);
        },
        routes: [
          GoRoute(
            path: '${Routes.folders.substring(1)}/:${Routes.idParameter}',
            builder: (_, state) {
              final token = state.pathParameters[Routes.tokenParameter] ?? '';
              final id = state.pathParameters[Routes.idParameter] ?? '';
              return SharedFolderPage(key: ValueKey('$token/$id'), token: token, folderId: id);
            },
          ),
          GoRoute(
            path: '${Routes.view.substring(1)}/:${Routes.idParameter}',
            builder: (_, state) {
              final token = state.pathParameters[Routes.tokenParameter] ?? '';
              final id = state.pathParameters[Routes.idParameter] ?? '';
              return SharedViewerPage(key: ValueKey('$token/$id'), token: token, fileId: id);
            },
          ),
        ],
      ),
      ShellRoute(
        builder: (context, state, child) => AdaptiveShell(location: state.uri.path, child: child),
        routes: [
          GoRoute(path: Routes.files, pageBuilder: (_, _) => _folderPage(Routes.rootFolderId)),
          GoRoute(
            path: '${Routes.folders}/:${Routes.idParameter}',
            pageBuilder: (_, state) => _folderPage(state.pathParameters[Routes.idParameter] ?? Routes.rootFolderId),
          ),
          GoRoute(
            path: '${Routes.file}/:${Routes.idParameter}',
            pageBuilder: (_, state) {
              final id = state.pathParameters[Routes.idParameter] ?? '';
              return NoTransitionPage(
                child: FileRoutePage(key: ValueKey(id), fileId: id),
              );
            },
          ),
          GoRoute(
            path: Routes.suggested,
            pageBuilder: (_, _) => const NoTransitionPage(child: SuggestedPage()),
          ),
          GoRoute(
            path: Routes.starred,
            pageBuilder: (_, _) => const NoTransitionPage(child: StarredPage()),
          ),
          GoRoute(
            path: Routes.shared,
            pageBuilder: (_, _) => const NoTransitionPage(child: SharedWithMePage()),
          ),
          GoRoute(
            path: Routes.trash,
            pageBuilder: (_, _) => const NoTransitionPage(child: TrashPage()),
          ),
          GoRoute(
            path: Routes.spaces,
            pageBuilder: (_, _) => const NoTransitionPage(child: SpacesPage()),
            routes: [
              GoRoute(
                path: ':${Routes.idParameter}${Routes.chat}',
                pageBuilder: (_, state) {
                  final id = state.pathParameters[Routes.idParameter] ?? '';
                  return NoTransitionPage(
                    child: SpaceChatPage(key: ValueKey(id), spaceId: id),
                  );
                },
              ),
              GoRoute(
                path: ':${Routes.idParameter}${Routes.trash}',
                pageBuilder: (_, state) {
                  final id = state.pathParameters[Routes.idParameter] ?? '';
                  return NoTransitionPage(
                    child: TrashPage(key: ValueKey(id), spaceId: id),
                  );
                },
              ),
            ],
          ),
          GoRoute(
            path: Routes.accountSettings,
            pageBuilder: (_, _) => const NoTransitionPage(child: PreferencesPage()),
          ),
        ],
      ),
      GoRoute(path: Routes.admin, redirect: (_, _) => Routes.adminUsers),
      ShellRoute(
        builder: (context, state, child) => AdminShell(location: state.uri.path, child: child),
        routes: [
          GoRoute(
            path: Routes.adminUsers,
            redirect: adminOnly,
            pageBuilder: (_, _) => const NoTransitionPage(child: UsersPage()),
          ),
          GoRoute(
            path: Routes.adminTasks,
            redirect: adminOnly,
            pageBuilder: (_, _) => const NoTransitionPage(child: TasksPage()),
          ),
          GoRoute(
            path: Routes.adminSettings,
            redirect: adminOnly,
            pageBuilder: (_, _) => const NoTransitionPage(child: SettingsPage()),
          ),
        ],
      ),
    ],
  );

  ref.onDispose(() {
    router.dispose();
    refresh.dispose();
  });
  return router;
});

Page<void> _folderPage(String folderId) => NoTransitionPage(
  child: FolderPage(key: ValueKey(folderId), folderId: folderId),
);

Future<String> _startPageOf(Ref ref) async {
  try {
    final preferences = await ref.read(preferencesControllerProvider.future);
    return preferences?.startPage.path ?? Routes.files;
  } on Exception {
    return Routes.files;
  }
}

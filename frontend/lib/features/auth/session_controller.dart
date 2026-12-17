import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/models/current_user.dart';
import '../../core/browser/browser_location.dart';
import '../chat/chat_draft_controller.dart';
import '../uploads/upload_queue_controller.dart';
import 'auth_service.dart';

final sessionControllerProvider = AsyncNotifierProvider<SessionController, CurrentUser?>(SessionController.new);

class SessionController extends AsyncNotifier<CurrentUser?> {
  @override
  Future<CurrentUser?> build() {
    listenSelf((previous, next) {
      final userId = previous?.value?.id;
      if (userId != null && userId != next.value?.id) {
        ref.invalidate(chatDraftProvider);
        ref.invalidate(uploadQueueProvider);
      }
    });
    return ref.read(authServiceProvider).restore();
  }

  Future<void> login({required String username, required String password, required bool rememberMe}) async {
    final user = await ref
        .read(authServiceProvider)
        .login(username: username, password: password, rememberMe: rememberMe);
    state = AsyncData(user);
  }

  Future<void> register({
    required String username,
    required String displayName,
    required String email,
    required String password,
  }) async {
    state = AsyncData(
      await ref
          .read(authServiceProvider)
          .register(username: username, displayName: displayName, email: email, password: password),
    );
  }

  Future<void> signUp({
    required String username,
    required String displayName,
    required String email,
    required String password,
  }) async {
    state = AsyncData(
      await ref
          .read(authServiceProvider)
          .signUp(username: username, displayName: displayName, email: email, password: password),
    );
  }

  Future<void> changePassword({required String currentPassword, required String newPassword}) async {
    state = AsyncData(
      await ref.read(authServiceProvider).changePassword(currentPassword: currentPassword, newPassword: newPassword),
    );
  }

  void requirePasswordChange() {
    if (state.value case final user? when !user.passwordChangeRequired) {
      state = AsyncData(user.copyWith(passwordChangeRequired: true));
    }
  }

  void loginWithOidc({String? returnUrl}) =>
      ref.read(browserLocationProvider).assign(ref.read(authServiceProvider).oidcLogin(returnUrl: returnUrl));

  Future<void> refresh() async {
    state = AsyncData(await ref.read(authServiceProvider).restore());
  }

  Future<void> logout() async {
    final providerLogout = await ref.read(authServiceProvider).logout();
    state = const AsyncData(null);
    if (providerLogout != null) {
      ref.read(browserLocationProvider).assign(providerLogout);
    }
  }

  void expire() {
    if (state.value != null) {
      state = const AsyncData(null);
    }
  }
}

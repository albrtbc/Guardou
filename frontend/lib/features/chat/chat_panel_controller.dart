import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../files/details_panel_controller.dart';

final chatPanelProvider = NotifierProvider<ChatPanelController, bool>(ChatPanelController.new);

class ChatPanelController extends Notifier<bool> {
  @override
  bool build() {
    ref.listen(detailsPanelProvider, (_, detailsOpen) {
      if (detailsOpen) {
        state = false;
      }
    });
    return false;
  }

  void toggle() => state ? hide() : show();

  void show() {
    ref.read(detailsPanelProvider.notifier).hide();
    state = true;
  }

  void hide() => state = false;
}

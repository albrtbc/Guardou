import 'package:flutter_riverpod/flutter_riverpod.dart';

final spacesExpandedProvider = NotifierProvider<SpacesExpandedController, bool>(SpacesExpandedController.new);

class SpacesExpandedController extends Notifier<bool> {
  @override
  bool build() => true;

  void toggle() => state = !state;
}

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:guardou/app/theme/app_theme.dart';

void main() {
  test('dark theme uses neutral surfaces and blue selection colors', () {
    final colors = AppTheme.dark().colorScheme;

    expect(colors.surface, const Color(0xFF131313));
    expect(colors.surfaceContainerLow, const Color(0xFF1B1B1B));
    expect(colors.secondaryContainer, const Color(0xFF004A77));
    expect(colors.onSecondaryContainer, const Color(0xFFC2E7FF));
    expect(colors.primaryContainer, const Color(0xFF37393B));
  });

  test('surfaces have no hue', () {
    for (final theme in [AppTheme.light(), AppTheme.dark()]) {
      final colors = theme.colorScheme;
      for (final color in [colors.surface, colors.surfaceContainerLow, colors.surfaceContainerHigh]) {
        expect(color.r, color.g);
        expect(color.g, color.b);
      }
    }
  });

  test('navigation tiles are compact', () {
    final drawer = AppTheme.light().navigationDrawerTheme;

    expect(drawer.tileHeight, 40);
    expect(drawer.iconTheme?.resolve({})?.size, 20);
  });

  testWidgets('removes the page transitions and the ink splash for reduced motion', (tester) async {
    final theme = AppTheme.light(reduceMotion: true);
    const child = SizedBox();
    final route = MaterialPageRoute<void>(builder: (_) => child);

    final builders = theme.pageTransitionsTheme.builders;
    expect(builders.keys, containsAll(TargetPlatform.values));
    for (final builder in builders.values) {
      final transition = builder.buildTransitions(
        route,
        tester.binding.rootElement!,
        kAlwaysCompleteAnimation,
        kAlwaysDismissedAnimation,
        child,
      );
      expect(transition, same(child));
    }
    expect(theme.splashFactory, NoSplash.splashFactory);
    expect(AppTheme.light().splashFactory, isNot(NoSplash.splashFactory));
  });
}

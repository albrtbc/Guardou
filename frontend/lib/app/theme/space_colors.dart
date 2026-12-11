import 'package:flutter/material.dart';

@immutable
class SpaceColors extends ThemeExtension<SpaceColors> {
  const SpaceColors(this._colors);

  factory SpaceColors.from(Brightness brightness) => SpaceColors({
    for (final MapEntry(key: name, value: hue) in hues.entries)
      name: ColorScheme.fromSeed(seedColor: hue, brightness: brightness).primary,
  });

  static const defaultName = 'blue';

  static const hues = {
    'blue': Color(0xFF2196F3),
    'indigo': Color(0xFF3F51B5),
    'purple': Color(0xFF9C27B0),
    'pink': Color(0xFFE91E63),
    'red': Color(0xFFF44336),
    'orange': Color(0xFFFF9800),
    'yellow': Color(0xFFFFC107),
    'lime': Color(0xFFCDDC39),
    'green': Color(0xFF4CAF50),
    'teal': Color(0xFF009688),
    'cyan': Color(0xFF00BCD4),
    'brown': Color(0xFF795548),
    'gray': Color(0xFF9E9E9E),
  };

  final Map<String, Color> _colors;

  Color of(String name) => _colors[name] ?? _colors[defaultName] ?? Colors.blue;

  static SpaceColors on(BuildContext context) {
    final theme = Theme.of(context);
    return theme.extension<SpaceColors>() ?? SpaceColors.from(theme.brightness);
  }

  @override
  SpaceColors copyWith({Map<String, Color>? colors}) => SpaceColors(colors ?? _colors);

  @override
  SpaceColors lerp(SpaceColors? other, double t) {
    if (other == null) {
      return this;
    }
    return SpaceColors({for (final name in hues.keys) name: Color.lerp(of(name), other.of(name), t) ?? of(name)});
  }
}

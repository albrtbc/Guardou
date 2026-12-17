import 'package:flutter/material.dart';

class FocusOutline extends StatelessWidget {
  const FocusOutline({
    super.key,
    required this.visible,
    required this.child,
    this.shape = const RoundedRectangleBorder(),
  });

  static const _width = 2.0;

  final bool visible;
  final OutlinedBorder shape;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    if (!visible) {
      return child;
    }
    final side = BorderSide(
      color: Theme.of(context).colorScheme.primary,
      width: _width,
      strokeAlign: BorderSide.strokeAlignInside,
    );
    return DecoratedBox(
      position: DecorationPosition.foreground,
      decoration: ShapeDecoration(shape: shape.copyWith(side: side)),
      child: child,
    );
  }
}

class KeyboardFocusOutline extends StatefulWidget {
  const KeyboardFocusOutline({super.key, required this.builder, this.shape = const RoundedRectangleBorder()});

  final OutlinedBorder shape;
  final Widget Function(BuildContext context, ValueChanged<bool> onFocusChange) builder;

  @override
  State<KeyboardFocusOutline> createState() => _KeyboardFocusOutlineState();
}

class _KeyboardFocusOutlineState extends State<KeyboardFocusOutline> {
  bool _focused = false;

  void _onFocusChange(bool focused) => setState(() => _focused = focused);

  @override
  Widget build(BuildContext context) {
    return FocusOutline(
      visible: _focused && FocusManager.instance.highlightMode == FocusHighlightMode.traditional,
      shape: widget.shape,
      child: widget.builder(context, _onFocusChange),
    );
  }
}

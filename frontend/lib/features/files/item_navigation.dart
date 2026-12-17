import 'package:flutter/rendering.dart';
import 'package:flutter/widgets.dart';

import 'drag_select_area.dart';

class ItemNavigation {
  const ItemNavigation(this._registry, this._order);

  static const _tolerance = 1.0;

  final ItemKeyRegistry _registry;
  final List<String> _order;

  String? neighbor(String? id, AxisDirection direction) {
    if (_order.isEmpty) {
      return null;
    }
    if (id == null || !_order.contains(id)) {
      return _order.first;
    }
    final origin = _boundsOf(id);
    if (origin == null) {
      return _byOrder(id, direction);
    }
    String? best;
    (double, double)? bestDistance;
    for (final candidate in _order) {
      final bounds = candidate == id ? null : _boundsOf(candidate);
      final distance = bounds == null ? null : _distance(origin, bounds, direction);
      if (distance != null && (bestDistance == null || _closer(distance, bestDistance))) {
        best = candidate;
        bestDistance = distance;
      }
    }
    return best;
  }

  String? edge({required bool last}) => _order.isEmpty ? null : (last ? _order.last : _order.first);

  void reveal(String id) {
    final context = _registry.contextOf(id);
    if (context != null) {
      Scrollable.ensureVisible(context, alignmentPolicy: _policyFor(context));
      return;
    }
    final position = _anyScrollPosition();
    final index = _order.indexOf(id);
    if (position == null || index < 0) {
      return;
    }
    final fraction = _order.length == 1 ? 0.0 : index / (_order.length - 1);
    position.jumpTo(position.minScrollExtent + (position.maxScrollExtent - position.minScrollExtent) * fraction);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (_registry.contextOf(id) case final built? when built.mounted) {
        Scrollable.ensureVisible(built, alignmentPolicy: _policyFor(built));
      }
    });
  }

  ScrollPositionAlignmentPolicy _policyFor(BuildContext context) {
    final box = context.findRenderObject();
    final viewport = box == null ? null : RenderAbstractViewport.maybeOf(box);
    if (box is! RenderBox || viewport is! RenderBox) {
      return ScrollPositionAlignmentPolicy.explicit;
    }
    final top = box.localToGlobal(Offset.zero, ancestor: viewport).dy;
    return top < 0 ? ScrollPositionAlignmentPolicy.keepVisibleAtStart : ScrollPositionAlignmentPolicy.keepVisibleAtEnd;
  }

  ScrollPosition? _anyScrollPosition() {
    for (final id in _order) {
      if (_registry.contextOf(id) case final context?) {
        return Scrollable.maybeOf(context)?.position;
      }
    }
    return null;
  }

  String? _byOrder(String id, AxisDirection direction) {
    final index = _order.indexOf(id) + (direction == AxisDirection.down || direction == AxisDirection.right ? 1 : -1);
    return index >= 0 && index < _order.length ? _order[index] : null;
  }

  Rect? _boundsOf(String id) {
    final box = _registry.contextOf(id)?.findRenderObject();
    if (box is! RenderBox || !box.attached || !box.hasSize) {
      return null;
    }
    return box.localToGlobal(Offset.zero) & box.size;
  }

  static (double, double)? _distance(Rect origin, Rect target, AxisDirection direction) {
    final overlapsRow = target.top < origin.bottom - _tolerance && target.bottom > origin.top + _tolerance;
    final horizontal = (target.center.dx - origin.center.dx).abs();
    final vertical = (target.center.dy - origin.center.dy).abs();
    return switch (direction) {
      AxisDirection.down when target.top >= origin.bottom - _tolerance => (target.top - origin.bottom, horizontal),
      AxisDirection.up when target.bottom <= origin.top + _tolerance => (origin.top - target.bottom, horizontal),
      AxisDirection.right when overlapsRow && target.left >= origin.right - _tolerance => (
        target.left - origin.right,
        vertical,
      ),
      AxisDirection.left when overlapsRow && target.right <= origin.left + _tolerance => (
        origin.left - target.right,
        vertical,
      ),
      _ => null,
    };
  }

  static bool _closer((double, double) distance, (double, double) best) {
    final (primary, secondary) = distance;
    final (bestPrimary, bestSecondary) = best;
    if ((primary - bestPrimary).abs() > _tolerance) {
      return primary < bestPrimary;
    }
    return secondary < bestSecondary;
  }
}

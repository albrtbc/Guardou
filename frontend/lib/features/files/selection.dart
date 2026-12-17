import 'package:flutter/foundation.dart';

@immutable
class Selection {
  const Selection({this.ids = const {}, this.anchor, this.lead, this.checkboxMode = false});

  static const empty = Selection();

  final Set<String> ids;
  final String? anchor;
  final String? lead;
  final bool checkboxMode;

  bool get isEmpty => ids.isEmpty;

  bool contains(String id) => ids.contains(id);

  Selection only(String id) => Selection(ids: {id}, anchor: id, lead: id, checkboxMode: checkboxMode);

  Selection toggle(String id) {
    final next = {...ids};
    if (!next.remove(id)) {
      next.add(id);
    }
    return Selection(ids: next, anchor: id, lead: id, checkboxMode: checkboxMode && next.isNotEmpty);
  }

  Selection extendTo(String id, List<String> order) {
    final from = order.indexOf(anchor ?? id);
    final to = order.indexOf(id);
    if (from < 0 || to < 0) {
      return only(id);
    }
    final range = order.sublist(from < to ? from : to, (from < to ? to : from) + 1);
    return Selection(ids: range.toSet(), anchor: anchor ?? id, lead: id, checkboxMode: checkboxMode);
  }

  Selection all(List<String> order) => Selection(
    ids: order.toSet(),
    anchor: order.isEmpty ? null : order.first,
    lead: order.contains(lead) ? lead : order.firstOrNull,
    checkboxMode: checkboxMode,
  );

  Selection withCheckboxMode(bool enabled) => Selection(ids: ids, anchor: anchor, lead: lead, checkboxMode: enabled);

  Selection retainOnly(Iterable<String> available) {
    final present = available.toSet();
    final kept = ids.where(present.contains).toSet();
    return Selection(
      ids: kept,
      anchor: present.contains(anchor) ? anchor : null,
      lead: present.contains(lead) ? lead : null,
      checkboxMode: checkboxMode && kept.isNotEmpty,
    );
  }

  @override
  bool operator ==(Object other) =>
      other is Selection &&
      setEquals(other.ids, ids) &&
      other.anchor == anchor &&
      other.lead == lead &&
      other.checkboxMode == checkboxMode;

  @override
  int get hashCode => Object.hash(Object.hashAllUnordered(ids), anchor, lead, checkboxMode);
}

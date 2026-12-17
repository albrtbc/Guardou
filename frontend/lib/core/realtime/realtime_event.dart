import '../../api/generated/models/notification_entry.dart';
import '../../api/generated/models/user_summary.dart';

sealed class RealtimeEvent {
  const RealtimeEvent();
}

final class ItemsChanged extends RealtimeEvent {
  const ItemsChanged(this.folderIds);

  ItemsChanged.fromJson(Map<String, Object?> json)
    : folderIds = {...(json['folderIds'] as List<Object?>).cast<String>()};

  final Set<String> folderIds;

  bool touchesAny(Iterable<String?> ids) => ids.any(folderIds.contains);
}

final class SharesChanged extends RealtimeEvent {
  const SharesChanged();
}

final class SpacesChanged extends RealtimeEvent {
  const SpacesChanged();
}

final class ChatChanged extends RealtimeEvent {
  const ChatChanged(this.spaceId, this.deletedMessageIds);

  ChatChanged.fromJson(Map<String, Object?> json)
    : spaceId = json['spaceId'] as String,
      deletedMessageIds = {...(json['deletedMessageIds'] as List<Object?>).cast<num>().map((id) => id.toInt())};

  final String spaceId;
  final Set<int> deletedMessageIds;
}

final class ChatTyping extends RealtimeEvent {
  const ChatTyping(this.spaceId, this.user);

  ChatTyping.fromJson(Map<String, Object?> json)
    : spaceId = json['spaceId'] as String,
      user = UserSummary.fromJson(json['user'] as Map<String, Object?>);

  final String spaceId;
  final UserSummary user;
}

final class NotificationReceived extends RealtimeEvent {
  const NotificationReceived(this.notification);

  NotificationReceived.fromJson(Map<String, Object?> json) : notification = NotificationEntry.fromJson(json);

  final NotificationEntry notification;
}

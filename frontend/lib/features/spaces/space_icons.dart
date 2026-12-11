import 'package:flutter/widgets.dart';
import 'package:fluentui_system_icons/fluentui_system_icons.dart';

import '../../app/theme/space_colors.dart';

abstract final class SpaceIcons {
  static const defaultName = 'folder';

  static const all = <String, IconData>{
    'folder': FluentIcons.folder_24_regular,
    'people': FluentIcons.people_24_regular,
    'home': FluentIcons.home_24_regular,
    'briefcase': FluentIcons.briefcase_24_regular,
    'building': FluentIcons.building_24_regular,
    'book': FluentIcons.book_24_regular,
    'document': FluentIcons.document_24_regular,
    'image': FluentIcons.image_24_regular,
    'video': FluentIcons.video_24_regular,
    'music': FluentIcons.music_note_2_24_regular,
    'camera': FluentIcons.camera_24_regular,
    'code': FluentIcons.code_24_regular,
    'database': FluentIcons.database_24_regular,
    'archive': FluentIcons.archive_24_regular,
    'box': FluentIcons.box_24_regular,
    'star': FluentIcons.star_24_regular,
    'heart': FluentIcons.heart_24_regular,
    'rocket': FluentIcons.rocket_24_regular,
    'lightbulb': FluentIcons.lightbulb_24_regular,
    'globe': FluentIcons.globe_24_regular,
    'airplane': FluentIcons.airplane_24_regular,
    'vehicle': FluentIcons.vehicle_car_24_regular,
    'game': FluentIcons.games_24_regular,
    'paint': FluentIcons.paint_brush_24_regular,
    'hat': FluentIcons.hat_graduation_24_regular,
    'money': FluentIcons.money_24_regular,
    'cart': FluentIcons.cart_24_regular,
    'gift': FluentIcons.gift_24_regular,
    'calendar': FluentIcons.calendar_ltr_24_regular,
    'chat': FluentIcons.chat_24_regular,
    'shield': FluentIcons.shield_24_regular,
    'beaker': FluentIcons.beaker_24_regular,
    'leaf': FluentIcons.leaf_one_24_regular,
    'pet': FluentIcons.animal_dog_24_regular,
    'food': FluentIcons.food_24_regular,
    'sport': FluentIcons.sport_24_regular,
  };

  static IconData of(String name) => all[name] ?? FluentIcons.folder_24_regular;
}

class SpaceIcon extends StatelessWidget {
  const SpaceIcon({super.key, required this.icon, required this.color, this.size});

  final String icon;
  final String color;
  final double? size;

  @override
  Widget build(BuildContext context) => Icon(SpaceIcons.of(icon), color: SpaceColors.on(context).of(color), size: size);
}

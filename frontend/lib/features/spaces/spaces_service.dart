import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/api_client.dart';
import '../../api/generated/models/space_entry.dart';
import '../../api/generated/models/space_request.dart';
import '../../core/api/api_providers.dart';

final spacesServiceProvider = Provider<SpacesService>((ref) => SpacesService(ref.watch(apiClientProvider)));

class SpacesService {
  const SpacesService(this._api);

  final ApiClient _api;

  Future<List<SpaceEntry>> list() => _api.spaces.getSpaces();

  Future<SpaceEntry> create(SpaceRequest request) => _api.spaces.createSpace(body: request);

  Future<SpaceEntry> update(String id, SpaceRequest request) => _api.spaces.updateSpace(id: id, body: request);

  Future<void> delete(String id) => _api.spaces.deleteSpace(id: id);

  Future<SpaceEntry> addMember(String id, String userId) => _api.spaces.addSpaceMember(id: id, userId: userId);

  Future<void> removeMember(String id, String userId) => _api.spaces.removeSpaceMember(id: id, userId: userId);
}

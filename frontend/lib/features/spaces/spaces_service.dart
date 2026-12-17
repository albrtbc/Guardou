import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../api/generated/api_client.dart';
import '../../api/generated/models/new_space_request.dart';
import '../../api/generated/models/passphrase_change_request.dart';
import '../../api/generated/models/passphrase_request.dart';
import '../../api/generated/models/space_entry.dart';
import '../../api/generated/models/space_request.dart';
import '../../core/api/api_providers.dart';

final spacesServiceProvider = Provider<SpacesService>((ref) => SpacesService(ref.watch(apiClientProvider)));

class SpacesService {
  const SpacesService(this._api);

  final ApiClient _api;

  Future<List<SpaceEntry>> list() => _api.spaces.getSpaces();

  Future<SpaceEntry> create(NewSpaceRequest request) => _api.spaces.createSpace(body: request);

  Future<SpaceEntry> update(String id, SpaceRequest request) => _api.spaces.updateSpace(id: id, body: request);

  Future<void> delete(String id) => _api.spaces.deleteSpace(id: id);

  Future<SpaceEntry> addMember(String id, String userId) => _api.spaces.addSpaceMember(id: id, userId: userId);

  Future<void> removeMember(String id, String userId) => _api.spaces.removeSpaceMember(id: id, userId: userId);

  Future<void> unlock(String id, String passphrase) => _api.spaces.unlockSpace(
    id: id,
    body: PassphraseRequest(passphrase: passphrase),
  );

  Future<void> lock(String id) => _api.spaces.lockSpace(id: id);

  Future<void> changePassphrase(String id, String passphrase, String newPassphrase) =>
      _api.spaces.changeSpacePassphrase(
        id: id,
        body: PassphraseChangeRequest(passphrase: passphrase, newPassphrase: newPassphrase),
      );
}

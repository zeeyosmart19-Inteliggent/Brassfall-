# Blocked or needs a person

## Five Unity registry packages will not download
- `com.unity.netcode.gameobjects`, `com.unity.services.multiplayer`, `com.unity.ai.navigation`, `com.unity.addressables`, `com.unity.localization`
- Error: "failed because it lacks valid authentication credentials", even though `unity auth status` reports signed in.
- Needed from Phase 9 (navigation) and Phase 14 (networking). Work before that uses built-in packages only.

# Blocked or needs a person

## Five Unity registry packages will not download
- `com.unity.netcode.gameobjects`, `com.unity.services.multiplayer`, `com.unity.ai.navigation`, `com.unity.addressables`, `com.unity.localization`
- Error: "failed because it lacks valid authentication credentials", even though `unity auth status` reports signed in.
- Worked around: navigation uses Unity's built-in NavMesh, and multiplayer uses this project's own UDP layer in `Code/Net`. Neither needs a package or an account.

## Internet play
- Local network play and joining by address work. Playing across the internet without opening a router port needs a relay service, which needs an account and may cost money. A person has to decide that.

## Not testable here
- Windows: no Windows PC. Untested.
- Sound has been checked by measurement only (levels, clipping, files present). Nobody has listened to it.
- Feel of movement and guns has not been judged by a person with a mouse in hand.
- Voice callouts: `NEEDS ARTIST`.

# Changelog

## 0.7.1
- Mod effects, items and creatures that draw pink on Linux or with Vulkan now draw properly when the game has the shader they need (moved here from the Community Patch).
- Adds an option to avoid a freeze when a location from a Jotunn mod first loads (moved here from the Community Patch).

## 0.7.0
- Ward owners can now set how far their ward protects, within limits admins set or can turn off.
- Adds an option to reduce or remove camera movement while riding a mount.

## 0.6.2
- Updated for Valheim 1.0.30.
- Removed spirit caller summon limiting, which 1.0.30 now handles properly.

## 0.6.1
- Fixes grass rebuilds clashing with Farlands
- Changes default grass draw distance to match new vanilla default.

## 0.6.0
- Boss music now keeps playing for the whole fight even when the game's continuous music setting is off, which players can turn off.
- Ladders and other steep stairs can now be walked up in one smooth motion instead of a series of hops, which admins can turn off.

## 0.5.4
- Adds an optional tracker that counts which objects are created the most, to help find something spawning far more than it should.
- The hammer can now remove boats and carts when WardIsLove is installed.

## 0.5.3
- Updated for Valheim 1.0.21
- The main menu's grass no longer disappears after leaving a world.

## 0.5.2
- Portal tags can now be longer, which admins can turn off.

## 0.5.1
- Hitting a bird now trains the skill of the weapon used, as hitting a creature does, which admins can turn off.
- Smelters, kilns, refineries and similar stations can now be filled quickly, shown in their hover text.

## 0.5.0
- Waves near the shore are now slightly lower (configurable), server synced.

## 0.4.2
- The Spirit Caller's different spirits now share one summon limit instead of each kind getting its own, which admins can turn off.
- Optional configuration which allows upgrading the Wisplight to increase mist dispersing distance (default off, configurable)

## 0.4.1

- Summoned minions now stay tied to their summoner when told to stay or when commanding tamed creatures is turned off, so they keep counting toward the summon limit and are dismissed when their summoner is gone.
- Adds an accessibility option to turn off the wavy heat effect in the Ashlands, which can make some players feel sick.

## 0.4.0

- Boss summon, wake and defeat announcements now only reach players near the boss instead of the whole server.

## 0.3.0

- Added Hildir Buys Spare Chests: once a chest has been handed in, Hildir buys spare copies of it through the sell button, with a configurable price per chest
- Fixed the `-simulationdistance` launch argument resetting a server's zone loading for the whole session: it now serves as the base, and Server Simulation Distance Cap and Distant Zone Load Radius still apply on top of it
- Removed the temporary skill spam diagnostics (Diagnose Player Object Creation)

## 0.2.0

- Added Commandable Tames: any tamed creature can be told to follow or stay, boars included
- Added World Save Notice Mode HUD setting (RelocateToTopLeft, Mute, Native) to prevent autosave notifications from obscuring the center of the screen.
- Added Deconstruct Boats And Carts: the hammer can remove unoccupied boats and carts
- Fixed early localization setup that made Jotunn misattribute the mod's RPCs to itself

## 0.1.3

- Added Diagnostics for skill spam

## 0.1.2

- Removes quick configuration button that was not wired up

## 0.1.1

- Added icon

## 0.1.0

- Initial release

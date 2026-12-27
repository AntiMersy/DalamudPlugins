# CrossKeys

A Dalamud plugin that gives every slot of the cross hotbar and the double cross hotbars its own keyboard key,
and lets you make hotbars of your own.

- `/crosskeys` opens the settings.
- Keys belong to a place on screen, so they follow the cross hotbar set that is showing.
- A key only matches with exactly the Ctrl, Shift and Alt it was bound with.
- **My hotbars** in the settings makes extra hotbars. Choose their size, position, keys and contents, the same for
  every job or different for each one.
- Fill your own slots by clicking them in edit mode, by copying from a game hotbar, or by dragging from the game.
- Drag an icon to another slot to move it, or away from the hotbar to take it off. **Lock slots** prevents this.
- Spells and weaponskills show the global cooldown. Abilities outside it show only their own cooldown.
- **Action combat**: tap Ctrl to hide the mouse, look around by moving it, and use hotbar slots with mouse 1 and
  mouse 2. Tap Ctrl again to get the mouse back, or hold it to borrow the mouse for a moment. The mouse also comes back
  while a game window is open.
  - With Tabnado 1.10.0 or newer, attacks go to the enemy at the crosshair. Skills for friends keep their target.
    Aiming at nobody lets go of the enemy.
  - Keys can be set for target lock, moving the lock, interacting, looking behind, going through allies and a skill wheel.
  - Ground skills land at the crosshair. The crosshair shows enemies, locks, casts and things to interact with.
- **Untarget** in the action combat keys drops your target at any time.
- **Sheathe or draw weapon** in the action combat keys puts your weapon away and draws it again, also outside action combat.
- Keys do nothing while typing, during cutscenes and on loading screens.

Build with the .NET 10 SDK: `dotnet build -c Release`. The result is `bin/Release/CrossKeys/latest.zip`.

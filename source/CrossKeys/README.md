# CrossKeys

A Dalamud plugin that gives every slot of the cross hotbar and the double cross hotbars its own keyboard key.

- `/crosskeys` opens the settings.
- Keys belong to a place on screen, so they follow the cross hotbar set that is showing.
- A key only matches with exactly the Ctrl, Shift and Alt it was bound with.
- Keys do nothing while typing, during cutscenes and on loading screens.

Build with the .NET 10 SDK: `dotnet build -c Release`. The result is `bin/Release/CrossKeys/latest.zip`.

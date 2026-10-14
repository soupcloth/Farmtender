# Farmtender

## A 2D top-down cozy game like Stardew Valley, where you run a farm to supply crops to your own pub.

```
Assets/Scripts/
├── Brewing/      Brewing: kettle, ignition minigame, fermentation tanks, transfer, keg delivery to the bar
├── Camera/       Camera follow (CameraController)
├── Core/         Interfaces (IHonkListener, IDrivableCar)
├── Editor/       TestSceneSetupTool (builds the test scene from code)
├── Farming/      Farming, crops, tile indicator (FarmingManager, CropNode, TileIndicator)
├── Interaction/  IInteractable, ISecondaryInteractable
├── Inventory/    InventoryManager, ItemData, SlotUI
├── Managers/     TimeManager, MoneyManager, LocalizationManager
├── Player/       PlayerController, PlayerInteraction, PlayerCarDriver
├── Save/         SaveManager, GameData (JSON at persistentDataPath/SaveData.json)
├── UI/           HUD, inventory, pause, main menu, tablet (TabletUI, store app)
└── World/        PubParkingManager, CanadaGoose, TeleportPortal
    └── Roads/    Car AI on a road graph (RoadGraph, RoadDriver, RoadTraffic, PubVisit, RoadCar, RoadCarSpawner)
```

See `AGENTS.md` for project rules and how the systems fit together.
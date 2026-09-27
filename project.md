# Farmtender

## A 2D top-down cozy game like Stardew Valley, where you run a farm to supply crops to your own pub.

```
Assets/Scripts/
├── Camera/       Camera Follow Logics (CameraController)
├── Core/         Interface (IHonkListener)
├── Editor/       TestSceneSetupTool
├── Farming/      Farming, Crop, Harvest logics (FarmingManager, CropNode, HarvestNode, TileIndicator)
├── Interaction/  IInteractable logics
├── Inventory/    Inventory Managers (InventoryManager, ItemData, SlotUI)
├── Managers/     TimeManager, LocalizationManager
├── Player/       PlayerController, PlayerInteraction
├── Save/         SaveManager, GameData (JSON to save game files, persistentDataPath/SaveData.json)
├── UI/           HUD, Inventory UI, Pause, MainMenu UI
└── World/        CarAI, CarSpawner, IntersectionManager, PubParkingManager,
                  CanadaGoose, TeleportPortal
```
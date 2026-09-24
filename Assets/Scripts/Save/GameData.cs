using System;
using System.Collections.Generic;

[Serializable]
public struct SavedSlot
{
    public string itemName;
    public int amount;
}

[Serializable]
public struct SavedCrop
{
    public float[] position;
    public string cropName;
    public int remainingHours;
}

[Serializable]
public struct SavedTile
{
    public int x;
    public int y;
    public int z;
}

[Serializable]
public class GameData
{
    public float[] playerPosition = new float[3];
    public int year;
    public int month;
    public int day;
    public int hour;
    public int minute;

    public List<SavedSlot> inventoryData = new List<SavedSlot>();
    public List<string> quickbarData = new List<string>();
    public List<SavedCrop> fieldData = new List<SavedCrop>();
    public List<SavedTile> tilledDirtData = new List<SavedTile>();
}

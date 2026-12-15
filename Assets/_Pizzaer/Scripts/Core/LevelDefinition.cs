using System;
using System.Collections.Generic;
using UnityEngine;

// Optional authoring data for a delivery level. The editor setup tool uses it
// to generate zones/orders, and designers can tweak the same values in the
// Inspector afterwards. Runtime only needs DeliveryManager, so this component
// is safe to keep on Core_GameManager.
public class LevelDefinition : MonoBehaviour
{
    [Serializable]
    public class CustomerBuilding
    {
        public Transform building;
        public string displayName = "Customer";
        public int houseNumber = 1;
        public string pizzaName = "Cheese";
        [TextArea] public string customerLine = "Thanks for the hot pizza!";
        public int reward = 10;
    }

    [Header("Identity")]
    public string levelLabel = "TOWN 2";
    public string shopDisplayName = "Grandpa Lim's Pizza Shop";
    [Tooltip("Empty = final level.")]
    public string nextSceneName = "";

    [Header("World")]
    public Transform shopBuilding;
    public List<CustomerBuilding> customers = new List<CustomerBuilding>();

    [Header("Generated Zones")]
    public float zoneWidth = 8f;
    public float zoneDepth = 8f;
    public float zoneHeight = 4f;
    [Tooltip("How far in front of a building the pizza is dropped.")]
    public float dropDistance = 3.5f;
    public float targetMarkerHeight = 8f;

    [Header("Shift")]
    public float shiftDurationSeconds = 180f;
    public int timeBonusPerDelivery = 15;
}

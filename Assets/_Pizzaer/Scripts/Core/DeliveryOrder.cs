using UnityEngine;

// Data for one delivery. Not a component — it shows as a list in DeliveryManager.
[System.Serializable]
public class DeliveryOrder
{
    public int houseNumber = 1;

    [Tooltip("Optional readable destination, e.g. 'Hospital' or 'Riverside House'. Falls back to 'House #N'.")]
    public string locationName = "";

    public string pizzaName = "Cheese";
    public string customerName = "Customer";
    [TextArea] public string customerLine = "Thank you!";
    public int reward = 10;

    // Used by the HUD and dialogue. Keeps old scenes working with only house numbers.
    public string DisplayName
    {
        get
        {
            return string.IsNullOrWhiteSpace(locationName)
                ? "House #" + houseNumber
                : locationName;
        }
    }
}

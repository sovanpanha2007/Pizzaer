using UnityEngine;

// Small session store so money survives level transitions without using
// DontDestroyOnLoad objects. Reset it when a new game starts.
public static class LevelProgress
{
    public static int Money;
    public static int LevelStartMoney;
    public static int CompletedLevels;

    // Domain reload can be disabled in the editor; reset on every Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Money = 0;
        LevelStartMoney = 0;
        CompletedLevels = 0;
    }

    public static void ResetForNewGame()
    {
        Money = 0;
        LevelStartMoney = 0;
        CompletedLevels = 0;
    }

    // Call once when a level's DeliveryManager starts.
    public static void BeginLevel(int moneyAtStart)
    {
        Money = moneyAtStart;
        LevelStartMoney = moneyAtStart;
    }

    // Call on every successful delivery so the next scene sees the new total.
    public static void CommitMoney(int money)
    {
        Money = money;
    }

    // Failed attempt: give back the money the player had when the level began.
    public static void FailLevel()
    {
        Money = LevelStartMoney;
    }

    public static void CompleteLevel()
    {
        CompletedLevels++;
    }
}

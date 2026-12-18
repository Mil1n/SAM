namespace SAM.API
{
    // Only the operations used by the editor. Tests can supply an in-memory client.
    public interface IUserStats
    {
        bool GetAchievementAndUnlockTime(string name, out bool unlocked, out uint unlockTime);
        bool GetStatValue(string name, out int value);
        bool GetStatValue(string name, out float value);
        bool SetAchievement(string name, bool state);
        bool SetStatValue(string name, int value);
        bool SetStatValue(string name, float value);
        bool StoreStats();
    }
}

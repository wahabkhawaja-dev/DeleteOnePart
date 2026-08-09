using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;

public class Game_Manager : MonoBehaviour
{
    struct LevelEntry
    {
        public int number;
        public GameObject prefab;
    }

    public static Game_Manager instance;
    [Space(5)]
    public Camera mainCam;
    
    [Space(5)]
    [Header("References")]
    [Space(5)]
    public Eraser_Controller eraser_Controller;
    [Space(5)]
    public UI_Manager ui_Manager;

    [Space(5)]
    [Header("Current Level")]
    public Level_Manager currentLevel;
    public int currentLevelNo = 1;

    [Space(5)]
    [Header("Input")]
    public bool haltInput = true;

    readonly List<LevelEntry> availableLevels = new List<LevelEntry>();

    void Awake()
    {
        instance = this;
    }
    
    void Start()
    {
        CacheAvailableLevels();

        if (availableLevels.Count == 0)
        {
            Debug.LogError("No level prefabs found in Resources/Levels.");
            return;
        }

        SaveSystem.Instance.totalLevels = availableLevels.Count;
        currentLevelNo = ResolveSavedLevelNumber(SaveSystem.Instance.DataFields.levelsUnlocked);
        StartLevel();
    }

    void StartLevel()
    {
        LoadLevel(currentLevelNo);
    }

    public void LoadLevel(int index)
    {
        CacheAvailableLevels();

        var levelEntry = availableLevels.FirstOrDefault(level => level.number == index);
        GameObject levlePrefab = levelEntry.prefab;

        if (levlePrefab == null)
        {
            Debug.LogError($"Level prefab not found for level number {index}.");
            return;
        }

        if (currentLevel != null)
        {
            Destroy(currentLevel.gameObject);
        }

        GameObject levelInstance = Instantiate(levlePrefab,Vector3.zero,Quaternion.identity);
        currentLevel = levelInstance.GetComponent<Level_Manager>();
        currentLevelNo = levelEntry.number;

        if (currentLevel == null)
        {
            Debug.LogError($"Level prefab '{levlePrefab.name}' does not have a Level_Manager component.");
        }

        DOVirtual.DelayedCall(1, () =>
        {
            haltInput = false;
        });

        ui_Manager.LoadLevelUIData(currentLevelNo, currentLevel.levelDescription);
    }

    public void LevelComplete() 
    {
        haltInput=true;
        ui_Manager.ShowCompleteUI();

        SaveSystem.Instance.DataFields.levelsUnlocked = GetNextLevelNumber(currentLevelNo);
    }

    void CacheAvailableLevels()
    {
        availableLevels.Clear();

        foreach (var prefab in Resources.LoadAll<GameObject>("Levels"))
        {
            if (prefab == null || !prefab.name.StartsWith("Level_"))
            {
                continue;
            }

            if (!int.TryParse(prefab.name.Substring(6), out int levelNumber))
            {
                continue;
            }

            availableLevels.Add(new LevelEntry
            {
                number = levelNumber,
                prefab = prefab
            });
        }

        availableLevels.Sort((left, right) => left.number.CompareTo(right.number));
    }

    int ResolveSavedLevelNumber(int savedLevelNumber)
    {
        if (availableLevels.Count == 0)
        {
            return 1;
        }

        if (availableLevels.Any(level => level.number == savedLevelNumber))
        {
            return savedLevelNumber;
        }

        return availableLevels[0].number;
    }

    int GetNextLevelNumber(int completedLevelNumber)
    {
        if (availableLevels.Count == 0)
        {
            return 1;
        }

        int currentIndex = availableLevels.FindIndex(level => level.number == completedLevelNumber);
        if (currentIndex < 0)
        {
            return availableLevels[0].number;
        }

        int nextIndex = (currentIndex + 1) % availableLevels.Count;
        return availableLevels[nextIndex].number;
    }

}

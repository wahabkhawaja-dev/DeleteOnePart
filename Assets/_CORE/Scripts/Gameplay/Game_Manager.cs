using DG.Tweening;
using UnityEngine;

public class Game_Manager : MonoBehaviour
{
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

    void Awake()
    {
        instance = this;
    }
    
    void Start()
    {
        currentLevelNo = SaveSystem.Instance.DataFields.levelsUnlocked;
        StartLevel();
    }

    void StartLevel()
    {
        LoadLevel(currentLevelNo);
    }

    public void LoadLevel(int index)
    {
        string resourcePath = $"Levels/Level_{index}";
        GameObject levlePrefab = Resources.Load<GameObject>(resourcePath);

        if (levlePrefab == null)
        {
            Debug.LogError($"Player prefab not found at: Resources/{resourcePath}");
            return;
        }

        GameObject levelInstance = Instantiate(levlePrefab,Vector3.zero,Quaternion.identity);
        currentLevel = levelInstance.GetComponent<Level_Manager>();

        if (currentLevel == null)
        {
            Debug.LogError($"level prefab '{resourcePath}' does not have a Level_Manager component.");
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

        if(SaveSystem.Instance.DataFields.levelsUnlocked >= SaveSystem.Instance.totalLevels) 
        {
            SaveSystem.Instance.DataFields.levelsUnlocked = 1;
            return;
        }


        SaveSystem.Instance.DataFields.levelsUnlocked++;
    }

}

using System;
using System.IO;
using UnityEngine;

public class SaveSystem : MonoBehaviour
{
    public static SaveSystem Instance;

    [Space()]
    public string path;

    [Space()]
    [Space()]
    public SaveDataFields DataFields;
    public int totalLevels;
    string jsonInString = "";

    void Awake()
    {
        Instance = this;

        DontDestroyOnLoad(this);
    }

    void Start()
    {
        try
        {
            path = Path.Combine(Application.persistentDataPath + "/SaveData.json");

            if (File.Exists(path))
            {
                LoadJSON();
            }

            else
            {
                CreateJSON();
            }
        }

        catch
        {
        }

    }

    #region JSON

    public void CreateJSON()
    {
        try
        {
            //Debug.Log("CREATING JSON......");

            jsonInString = JsonUtility.ToJson(DataFields, true);

            File.WriteAllText(path, jsonInString);
        }

        catch
        {

        }

        if (File.Exists(path))
        {
            LoadJSON();
        }
    }

    public void LoadJSON()
    {
        try
        {
            //Debug.Log("LOADING JSON......");

            string loadedJsonDataString = File.ReadAllText(path);

            JsonUtility.FromJsonOverwrite(loadedJsonDataString, DataFields);
        }

        catch
        {

        }
    }

    public void SaveJSON()
    {
        try
        {
            //Debug.Log("SAVING JSON......");

            jsonInString = JsonUtility.ToJson(DataFields, true);

            File.WriteAllText(path, jsonInString);
        }

        catch
        {

        }
    }

    #endregion

    void OnApplicationQuit()
    {
        try
        {
            SaveJSON();
        }
        catch { }
    }

    public void OnApplicationPause()
    {
        try
        {
            SaveJSON();
        }
        catch { }
    }
}

[Serializable]
public class SaveDataFields
{
    [Space()]
    public int levelsUnlocked = 1;
    public int selectedAvatar = 0;
    public string playerName = "Player";

  
}

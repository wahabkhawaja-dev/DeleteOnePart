using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UI_Manager : MonoBehaviour
{
    [Space(10)]
    [Header("Canvas")]
    [SerializeField] Canvas gameplay_canvas;
    [SerializeField] Canvas complete_canvas;
    [SerializeField] Canvas playerProfile_canvas;
    [Space(10)]
    [SerializeField] TMP_Text levelNo_text;
    [SerializeField] TMP_Text levelDescrip_text;
    [Space(10)]
    [Header("All Canvas")]
    [SerializeField] List<Canvas> allCanvas;
    [Space(10)]
    [Header("Avatars")]
    [SerializeField] Image AvatarImg;
    public Sprite[] avatarSprites; // Array of available avatar sprites
    [Space(10)]
    [Header("Hint")]
    [SerializeField] GameObject hintButton;
    [Space(10)]
    [Header("Complete")]
    [SerializeField] ParticleSystem comp_particles;
    public static bool isLvlCompleted;
    // Start is called before the first frame update
    void Start()
    {
        isLvlCompleted = false;
        UpdateAvatar();

        hintButton.transform.DOScale(Vector3.zero, 0.01f);

        DOVirtual.DelayedCall(1f, () =>
        {
            hintButton.transform.DOScale(Vector3.one, 0.25f);
        });
    }

    #region Start Data Update
    public void UpdateAvatar()
    {
        AvatarImg.sprite = avatarSprites[SaveSystem.Instance.DataFields.selectedAvatar];
    }

    public void LoadLevelUIData(int levelNo, string descp)
    {

        levelNo_text.text = string.Format("LEVEL {0}", levelNo);
        levelDescrip_text.text = descp;
    }

    #endregion

    #region Comeplete
    public void ShowCompleteUI()
    {
        if (isLvlCompleted)
            return;

        if (comp_particles != null)
            comp_particles.Play();
        if (gameplay_canvas != null)
            gameplay_canvas.enabled = false;
        AudioManager.PlaySFX(SFXClip.level_win);
        HideEraser();

        if (complete_canvas == null)
        {
            DOVirtual.DelayedCall(1f, delegate
            {
                GameObject completePrefab = Resources.Load<GameObject>("UI/Canvas_Complete");
                if (completePrefab != null)
                {
                    GameObject completeInstance = Instantiate(completePrefab);
                    complete_canvas = completeInstance.GetComponent<Canvas>();
                    allCanvas.Add(complete_canvas);


                    if (complete_canvas != null)
                    {
                        ShowCompleteCanvas();
                    }
                }
                else
                {
                    Debug.LogError("CompleteCanvas prefab not found in Resources/UI/");
                }
            });
        }
        else
        {
            DOVirtual.DelayedCall(0.05f, ShowCompleteCanvas);
        }


        isLvlCompleted = true;

    }

    #endregion

    #region Player Profile

    public void ShowPlayerProfile()
    {
        HideEraser();
        if (playerProfile_canvas == null)
        {
            GameObject profilePrefab = Resources.Load<GameObject>("UI/Canvas_Profile");
            if (profilePrefab != null)
            {
                GameObject completeInstance = Instantiate(profilePrefab);
                playerProfile_canvas = completeInstance.GetComponent<Canvas>();
                allCanvas.Add(playerProfile_canvas);


                if (playerProfile_canvas != null)
                    playerProfile_canvas.enabled = true;

                return;
            }
            else
            {
                Debug.LogError("CompleteCanvas prefab not found in Resources/UI/");
            }

        }

        if (playerProfile_canvas != null)
            playerProfile_canvas.enabled = true;

        AudioManager.PlaySFX(SFXClip.button_click);
    }

    #endregion


    void HideEraser()
    {
        Game_Manager.instance.eraser_Controller.spriteRenderer.gameObject.SetActive(false);
    }

    void ShowCompleteCanvas()
    {
        if (complete_canvas == null)
            return;

        complete_canvas.enabled = true;

        RectTransform rectTransform = complete_canvas.GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            rectTransform.localScale = Vector3.one;
        }
    }

    public void Next()
    {
        AudioManager.PlaySFX(SFXClip.button_click);

        SceneManager.LoadScene(1);
    }

    public void UseHint()
    {
        AudioManager.PlaySFX(SFXClip.button_click);
        hintButton.SetActive(false);
        Game_Manager.instance.currentLevel.EnableHint();
    }

    public bool IsUIScreenActive()
    {
        foreach (Canvas screen in allCanvas)
        {
            if (screen != null && screen.enabled)
            {
                return true;
            }
        }
        return false;
    }
}

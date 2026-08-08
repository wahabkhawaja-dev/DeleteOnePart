using System;
using UnityEngine;
using ScratchCardAsset;
using DG.Tweening;

[Serializable]
public enum CardType
{
    None,
    complete,
    fail
};

[Serializable]
public struct LevelData
{
    public ScratchCardManager ScratchCardManager;
    public CardType CardType;
}

[Serializable]
public struct AnimationData
{
    public DOTweenAnimation[] tweenAnim;
    public Animator[] animator;
}

public class Level_Manager : MonoBehaviour
{
    [Space()]
    [Header("Description")]
    public string levelDescription;
    [Space()]
    [Header("Level Data")]
    public LevelData[] levelData;
    [Space()]
    [Header("Hint")]
    [SerializeField] SpriteRenderer itemForHint;
    bool hintEnable;

    [Space]
    public GameObject[] objs_start;
    public GameObject[] objs_complete;
    [Space]
    [Header("Animations")]
    public AnimationData s_ainmItems; // Start animation items
    public AnimationData c_ainmItems; // Complete animation items
    [Space]
    [SerializeField] float progressLimit = 0.85f;

    bool isCompleted;

    void Start()
    {
        Game_Manager.instance.eraser_Controller.onEraserPicked += OnEraserPicked;
        Game_Manager.instance.eraser_Controller.onEraserReleased += OnEraserReleased;

        DOVirtual.DelayedCall(0.1f, () =>
        {
            foreach (LevelData data in levelData)
            {
                data.ScratchCardManager.Card.ToolTip = Game_Manager.instance.eraser_Controller.spriteRenderer.gameObject;
                data.ScratchCardManager.Card.ClearInstantly();
                data.ScratchCardManager.Card.Mode = ScratchCard.ScratchMode.Erase;
            }
        });
    }

    #region Erase Working
    void OnEraserPicked()
    {
        if (Game_Manager.instance.haltInput)
            return;

        foreach (var scratchObj in levelData)
        {
            scratchObj.ScratchCardManager.InputEnabled = true;
            scratchObj.ScratchCardManager.Card.InputEnabled = true;
        }

        if (hintEnable)
        {
            PlayHintAnim(false); // Stop and reset hint animation
        }
    }

    void OnEraserReleased()
    {
        if (Game_Manager.instance.haltInput)
            return;

        Game_Manager.instance.eraser_Controller.transform.DOLocalMoveX(100, 0.001f);

        foreach (var scratchObj in levelData)
        {
            scratchObj.ScratchCardManager.InputEnabled = false;
            scratchObj.ScratchCardManager.Card.InputEnabled = false;
            scratchObj.ScratchCardManager.Card.IsScratching = false;
        }

        foreach (var scratchObj in levelData)
        {
            if (scratchObj.CardType == CardType.complete)
            {
                if (scratchObj.ScratchCardManager.Progress.GiveProgress() > progressLimit && !isFailScratched())
                {
                    StepCompleted();
                    scratchObj.ScratchCardManager.Card.FillInstantly();
                }
                else
                {
                    DOVirtual.DelayedCall(0.05f, () =>
                    {
                        scratchObj.ScratchCardManager.Card.Clear();
                        scratchObj.ScratchCardManager.Card.ClearInstantly();
                    });
                }
            }
            else
            {
                DOVirtual.DelayedCall(0.05f, () =>
                {
                    scratchObj.ScratchCardManager.Card.Clear();
                    scratchObj.ScratchCardManager.Card.ClearInstantly();
                });
            }
        }

        if (hintEnable && !isCompleted)
        {
            PlayHintAnim(true); // Restart hint animation
        }
    }

    bool isFailScratched()
    {
        foreach (var scratchObj in levelData)
        {
            if (scratchObj.CardType == CardType.fail && scratchObj.ScratchCardManager.Progress.GiveProgress() > 0.01f)
            {
                return true;
            }
        }
        return false;
    }
    #endregion

    #region Complete
    public void StepCompleted()
    {
        Game_Manager.instance.LevelComplete();
        isCompleted = true;

        if (objs_start != null)
        {
            foreach (var obj in objs_start)
            {
                obj.SetActive(false);
            }
        }
        if (objs_complete != null)
        {
            foreach (var obj in objs_complete)
            {
                obj.SetActive(true);
            }
        }

        // Stop start animations
        if (s_ainmItems.tweenAnim != null)
        {
            foreach (DOTweenAnimation tween in s_ainmItems.tweenAnim)
            {
                if (tween != null)
                {
                    tween.DOKill();
                }
            }
        }
        if (s_ainmItems.animator != null)
        {
            foreach (Animator animator in s_ainmItems.animator)
            {
                if (animator != null)
                {
                    animator.enabled = false;
                }
            }
        }

        // Start complete animations
        if (c_ainmItems.tweenAnim != null)
        {
            foreach (DOTweenAnimation tween in c_ainmItems.tweenAnim)
            {
                if (tween != null)
                {
                    tween.DORestart();
                }
            }
        }
        if (c_ainmItems.animator != null)
        {
            foreach (Animator animator in c_ainmItems.animator)
            {
                if (animator != null)
                {
                    animator.enabled = true;
                }
            }
        }
    }
    #endregion

    #region Hint
    public void EnableHint()
    {
        hintEnable = true;
        PlayHintAnim(true); // Start hint animation
    }

    void PlayHintAnim(bool toggle)
    {
        if (itemForHint == null)
            return;

        // Kill any existing animation to prevent overlap
        itemForHint.DOKill();

        if (toggle && !isCompleted)
        {
            // Start fade in-out animation
            itemForHint.DOFade(0.2f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.Linear);
        }
        else
        {
            // Stop animation and reset alpha to 1 (fully opaque)
            itemForHint.color = new Color(itemForHint.color.r, itemForHint.color.g, itemForHint.color.b, 1f);
        }
    }
    #endregion

    void OnDestroy()
    {
        Game_Manager.instance.eraser_Controller.onEraserPicked -= OnEraserPicked;
        Game_Manager.instance.eraser_Controller.onEraserReleased -= OnEraserReleased;

        // Clean up hint animation
        if (itemForHint != null)
        {
            itemForHint.DOKill();
        }
    }
}
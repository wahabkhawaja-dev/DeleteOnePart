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

    // Cards sharing a non-empty groupId are one logical thing (a pair of eyebrows, the
    // two lenses of a pair of shades). They are evaluated together, so erasing half of
    // a group no longer counts as erasing the whole thing.
    // Empty means "this card is its own group", which is how every pre-grouping level
    // deserializes - so old prefabs behave exactly as they always did.
    public string groupId;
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
    public SpriteRenderer itemForHint;
    bool hintEnable;

    [Space]
    public GameObject[] objs_start;
    public GameObject[] objs_complete;
    [Space]
    [Header("Animations")]
    public AnimationData s_ainmItems; // Start animation items
    public AnimationData c_ainmItems; // Complete animation items
    [Space]
    public float progressLimit = 0.85f;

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

        // Evaluate once per release rather than per card, so a multi-part solver is
        // judged as a whole and StepCompleted can never fire twice.
        string solvedGroup = isFailScratched() ? null : FindSolvedGroup();

        foreach (var scratchObj in levelData)
        {
            bool isWinningCard = solvedGroup != null
                                 && scratchObj.CardType == CardType.complete
                                 && GroupKeyOf(scratchObj) == solvedGroup;

            if (isWinningCard)
            {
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

        if (solvedGroup != null)
        {
            StepCompleted();
        }

        if (hintEnable && !isCompleted)
        {
            PlayHintAnim(true); // Restart hint animation
        }
    }

    // Ungrouped cards each get a unique key so they stay independent.
    string GroupKeyOf(LevelData data)
    {
        if (!string.IsNullOrEmpty(data.groupId))
        {
            return data.groupId;
        }

        return "#" + data.ScratchCardManager.GetInstanceID();
    }

    // Reads live progress off the GPU, then defers to the pure scoring rule below.
    string FindSolvedGroup()
    {
        var keys = new System.Collections.Generic.List<string>();
        var progress = new System.Collections.Generic.List<float>();

        foreach (var scratchObj in levelData)
        {
            if (scratchObj.CardType != CardType.complete)
            {
                continue;
            }

            keys.Add(GroupKeyOf(scratchObj));
            progress.Add(scratchObj.ScratchCardManager.Progress.GiveProgress());
        }

        return PickSolvedGroup(keys, progress, progressLimit);
    }

    /// <summary>
    /// A solver group is solved when its AVERAGE progress clears the limit, so every
    /// part has to be erased - erasing one of two eyebrows must not win the level.
    /// Single-card groups reduce to the original "progress > limit" rule exactly.
    /// Pure function, no Unity state, so it can be checked without entering Play Mode.
    /// </summary>
    public static string PickSolvedGroup(
        System.Collections.Generic.IList<string> keys,
        System.Collections.Generic.IList<float> progress,
        float limit)
    {
        var totals = new System.Collections.Generic.Dictionary<string, float>();
        var counts = new System.Collections.Generic.Dictionary<string, int>();
        var order = new System.Collections.Generic.List<string>();

        for (int i = 0; i < keys.Count; i++)
        {
            string key = keys[i];
            if (!totals.ContainsKey(key))
            {
                order.Add(key);
            }

            totals.TryGetValue(key, out float total);
            counts.TryGetValue(key, out int count);
            totals[key] = total + progress[i];
            counts[key] = count + 1;
        }

        foreach (string key in order)
        {
            if (totals[key] / counts[key] > limit)
            {
                return key;
            }
        }

        return null;
    }

    // Any scratched fail card fails the attempt, grouped or not.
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
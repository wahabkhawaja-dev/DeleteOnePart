using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum SFXClip
{
    level_win,
    level_lose,
    button_click
}

public class AudioManager : MonoBehaviour
{
    public static Action<SFXClip> OnPlaySFX;

    private static AudioManager instance;
    private Dictionary<SFXClip, AudioClip> sfxClips;
    [SerializeField] AudioSource sfxSource;

    void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

       
        sfxClips = new Dictionary<SFXClip, AudioClip>();

        LoadAllSFX();
        OnPlaySFX += PlayClip;
    }

    private void LoadAllSFX()
    {
        foreach (SFXClip clipType in Enum.GetValues(typeof(SFXClip)))
        {
            AudioClip clip = Resources.Load<AudioClip>("SFX/" + clipType);
            if (clip != null)
                sfxClips[clipType] = clip;
            else
                Debug.LogWarning($"Missing SFX file: Resources/SFX/{clipType}.wav");
        }
    }

    private void PlayClip(SFXClip clipType)
    {
        if (sfxClips.TryGetValue(clipType, out AudioClip clip))
        {
            sfxSource.PlayOneShot(clip);
        }
        else
        {
            Debug.LogWarning($"Clip not found: {clipType}");
        }
    }

    public static void PlaySFX(SFXClip clip)
    {
        OnPlaySFX?.Invoke(clip);
    }
}

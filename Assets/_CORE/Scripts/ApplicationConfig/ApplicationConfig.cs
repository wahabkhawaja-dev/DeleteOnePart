using UnityEngine;

public class ApplicationConfig : MonoBehaviour
{
    void Start()
    {
        Input.multiTouchEnabled = false;

        #region FPS Setting

        RefreshRate refreshRate = Screen.currentResolution.refreshRateRatio;
        float targetFrameRate = (float)refreshRate.numerator / refreshRate.denominator;
        int frameRate = Mathf.RoundToInt(targetFrameRate);

        // Fallback to 60 FPS if refresh rate is unexpected
        if (frameRate != 60 && frameRate != 90 && frameRate != 120)
        {
            frameRate = 60;
        }

        Application.targetFrameRate = frameRate;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        //Debug.Log($"Target Frame Rate set to: {frameRate}");

        #endregion
    }
}
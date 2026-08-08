using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class PlayerProfileManager : MonoBehaviour
{
    [SerializeField] Canvas canvas;
    [Header("Avatar Selection")]
    [SerializeField] private Button[] avatarButtons; // Buttons for selecting avatars
    [SerializeField] private Image playerAvatarImage1; // First UI Image to display selected avatar
    [SerializeField] private Image selectorImage; // Selector image to highlight selected avatar button

    [Header("Player Name")]
    [SerializeField] private TMP_InputField playerNameInput; // Input field for player name

    [Header("Save Settings")]
    [SerializeField] private Button saveButton; // Button to save profile

    private int selectedAvatarIndex = -1; // Current selected avatar index (-1 means no selection)
    private string playerName = "Player"; // Default player name

    void Start()
    {
        // Load saved profile data or set default
        LoadProfile();

        // Initialize UI
        UpdateAvatarUI();
        UpdateNameUI();
        UpdateSelectorUI();

        // Setup button listeners
        SetupAvatarButtons();
        if (saveButton != null)
        {
            saveButton.onClick.AddListener(SaveProfile);
        }

        // Setup input field listener
        if (playerNameInput != null)
        {
            playerNameInput.onValueChanged.AddListener(OnNameInputChanged);
        }
    }

    void OnDestroy()
    {
        // Remove listeners to prevent memory leaks
        if (saveButton != null)
        {
            saveButton.onClick.RemoveListener(SaveProfile);
        }

        if (playerNameInput != null)
        {
            playerNameInput.onValueChanged.RemoveListener(OnNameInputChanged);
        }

        foreach (Button button in avatarButtons)
        {
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
            }
        }
    }

    private void SetupAvatarButtons()
    {
        for (int i = 0; i < avatarButtons.Length; i++)
        {
            if (i < Game_Manager.instance.ui_Manager.avatarSprites.Length)
            {
                int index = i; // Capture index for closure
                avatarButtons[i].onClick.AddListener(() => SelectAvatar(index));

                // Set button image to corresponding avatar sprite
                Image buttonImage = avatarButtons[i].GetComponent<Image>();
                if (buttonImage != null && Game_Manager.instance.ui_Manager.avatarSprites[i] != null)
                {
                    buttonImage.sprite = Game_Manager.instance.ui_Manager.avatarSprites[i];
                }
            }
        }
    }

    private void SelectAvatar(int index)
    {
        if (index >= 0 && index < Game_Manager.instance.ui_Manager.avatarSprites.Length)
        {
            selectedAvatarIndex = index;
            UpdateAvatarUI();
            UpdateSelectorUI();
            AudioManager.PlaySFX(SFXClip.button_click);
        }
    }

    private void UpdateAvatarUI()
    {
        Sprite selectedSprite = selectedAvatarIndex >= 0 && selectedAvatarIndex < Game_Manager.instance.ui_Manager.avatarSprites.Length
            ? Game_Manager.instance.ui_Manager.avatarSprites[selectedAvatarIndex]
            : null;

        if (playerAvatarImage1 != null)
        {
            playerAvatarImage1.sprite = selectedSprite;
            playerAvatarImage1.enabled = selectedSprite != null;
        }

    }

    private void UpdateSelectorUI()
    {
        if (selectorImage == null || selectorImage.GetComponent<RectTransform>() == null)
            return;

        RectTransform selectorRect = selectorImage.GetComponent<RectTransform>();

        if (selectedAvatarIndex >= 0 && selectedAvatarIndex < avatarButtons.Length && avatarButtons[selectedAvatarIndex] != null)
        {
            RectTransform buttonRect = avatarButtons[selectedAvatarIndex].GetComponent<RectTransform>();
            if (buttonRect != null)
            {
                // Match anchored position and size
                selectorRect.anchoredPosition = buttonRect.anchoredPosition;
                selectorRect.sizeDelta = buttonRect.sizeDelta;
                selectorImage.enabled = true;
            }
            else
            {
                selectorImage.enabled = false;
            }
        }
        else
        {
            // Hide selector image if no avatar is selected
            selectorImage.enabled = false;
        }
    }

    private void OnNameInputChanged(string newName)
    {
        playerName = string.IsNullOrEmpty(newName) ? "Player" : newName;
    }

    private void UpdateNameUI()
    {
        if (playerNameInput != null)
        {
            playerNameInput.text = playerName;
        }
    }

    private void SaveProfile()
    {
        // Save avatar index and player name using SaveSystem
        if (SaveSystem.Instance != null)
        {
            SaveSystem.Instance.DataFields.selectedAvatar = selectedAvatarIndex;
            SaveSystem.Instance.DataFields.playerName = playerName;
            Debug.Log("Profile saved: Avatar Index = " + selectedAvatarIndex + ", Name = " + playerName);
        }
        else
        {
            Debug.LogError("SaveSystem instance is null!");
        }

        if (canvas != null)
        {
            canvas.enabled = false;
        }
        Game_Manager.instance.ui_Manager.UpdateAvatar();

        AudioManager.PlaySFX(SFXClip.button_click);
    }

    private void LoadProfile()
    {
        // Load avatar index and player name from SaveSystem
        if (SaveSystem.Instance != null)
        {
            selectedAvatarIndex = SaveSystem.Instance.DataFields.selectedAvatar;
            playerName = string.IsNullOrEmpty(SaveSystem.Instance.DataFields.playerName)
                ? "Player"
                : SaveSystem.Instance.DataFields.playerName;
        }
        else
        {
            Debug.LogError("SaveSystem instance is null! Using defaults.");
            SetDefaultAvatar();
            playerName = "Player";
        }

        // Validate avatar index
        if (selectedAvatarIndex < -1 || selectedAvatarIndex >= Game_Manager.instance.ui_Manager.avatarSprites.Length)
        {
            SetDefaultAvatar();
        }
    }

    private void SetDefaultAvatar()
    {
        // Set the first avatar as default if available
        if (Game_Manager.instance.ui_Manager.avatarSprites.Length > 0)
        {
            selectedAvatarIndex = 0;
        }
        else
        {
            selectedAvatarIndex = -1; // No avatars available
        }
    }

    public void ResetProfile()
    {
        SetDefaultAvatar();
        playerName = "Player";
        UpdateAvatarUI();
        UpdateNameUI();
        UpdateSelectorUI();
        SaveProfile(); // Save the reset state
    }

    private IEnumerator UpdateSelectorAfterFrame()
    {
        // Wait for end of frame to ensure layout is updated
        yield return new WaitForEndOfFrame();
        UpdateSelectorUI();
    }
}
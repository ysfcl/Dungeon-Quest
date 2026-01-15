using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu_sc : MonoBehaviour
{
    public Slider volumeSlider;
    public Slider sfxSlider;
    
    [Header("AI Mode")]
    public Button aiModeButton;
    public Text aiButtonText; // veya TMPro.TextMeshProUGUI
    
    private bool useAI = false;

    void Start()
    {
        volumeSlider.value = PlayerPrefs.GetFloat("MusicVolume", 1f);
        sfxSlider.value = PlayerPrefs.GetFloat("SFXVolume", 1f);
        
        // AI durumunu yükle
        useAI = PlayerPrefs.GetInt("UseAI", 0) == 1;
        UpdateAIButtonText();
    }

    public void PlayGame()
    {
        SceneManager.LoadScene("Sahne");
    }
    
    // YENİ: AI toggle butonu
    public void ToggleAIMode()
    {
        useAI = !useAI;
        PlayerPrefs.SetInt("UseAI", useAI ? 1 : 0);
        PlayerPrefs.Save();
        
        UpdateAIButtonText();
        
        Debug.Log($" AI Modu: {(useAI ? "AÇIK (Eğitilmiş model kullanılacak)" : "KAPALI (Rastgele hareket)")}");
    }
    
    private void UpdateAIButtonText()
    {
        if (aiButtonText != null)
        {
            aiButtonText.text = useAI ? " AI: AÇIK ✓" : " AI: KAPALI";
        }
    }

    public void OnVolumeChanged()
    {
        MusicManager_sc.instance.SetVolume(volumeSlider.value);
    }

    public void OnSFXVolumeChanged()
    {
        SFXManager_sc.instance.SetSFXVolume(sfxSlider.value);
    }
}

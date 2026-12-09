using UnityEngine;
using System.Collections;
using UnityEngine.UI;

///Developed By Indie Studio
///https://www.assetstore.unity3d.com/en/#!/publisher/9268
///www.indiestd.com
///info@indiestd.com

public class Options : MonoBehaviour
{
	public Slider musicSlider;
	public Slider sfxSlider;
	public Slider voiceSlider;
	//public Toggle skillAnimToggle;

	public float TimerToSave = -1;
	//public Dropdown VoiceDropdown;

	// Use this for initialization
	
	private void OnEnable()
	{
		if (SaveSetting.Current == null) // N6: settings may not be loaded yet
			SaveLoad.LoadGameSetting();
		SetMusicValue(SaveSetting.Current.volumeMusic);
		SetSFXValue(SaveSetting.Current.volumeSFX);
		SetVoiceValue(SaveSetting.Current.volumeVoice);
		/*switch (SaveSetting.Current.voiceLang)
		{
			case 0:
				VoiceDropdown.value = 0;break;
			default:
				VoiceDropdown.value = 1;
				break;
		}
		*/
		//if (skillAnimToggle != null) skillAnimToggle.isOn = !SaveData.Current.bTurnOffSkillAnimation;
	}

	// N6: persist slider changes when the options panel closes
	private void OnDisable()
	{
		if (SaveSetting.Current != null)
			SaveLoad.SaveGameSetting();
	}

	/// <summary>
	/// On music slider change event.
	/// </summary>
	public void OnMusicSliderChange()
	{
		SetMusicValue(musicSlider.value);
	}
	public void OnSFXSliderChange()
	{
		SetSFXValue(sfxSlider.value);
	}
	public void OnVoiceSliderChange()
	{
		SetVoiceValue(voiceSlider.value);
	}
	private void SetMusicValue(float value)
	{
		AudioControl.Instance.ChangeDefaultVolumeOfGroup("BGM", value);
		musicSlider.value = value;

	}
	private void SetSFXValue(float value)
	{
		AudioControl.Instance.ChangeDefaultVolumeOfGroup("SFX", value);
		AudioControl.Instance.ChangeDefaultVolumeOfGroup("SFXUnique", value);
		AudioControl.Instance.ChangeDefaultVolumeOfGroup("SFXBattle", value);
		sfxSlider.value = value;
	}
	private void SetVoiceValue(float value)
	{

		AudioControl.Instance.ChangeDefaultVolumeOfGroup("Voice", value);
		AudioControl.Instance.ChangeDefaultVolumeOfGroup("VoiceBG", value);
		voiceSlider.value = value;
	}

	public void ExitGame()
	{
		Application.Quit();
	}

	public void ChangeVoiceLanguage(int option)
	{
		var lang = option == 0 ? LocalizeManager.Language.EN : LocalizeManager.Language.JP;
		if (SaveSetting.Current.voiceLang == (int)lang)
			return;
		SaveSetting.Current.voiceLang = (int)lang;
		SaveLoad.SaveGameSetting(false);
	}
}

using UnityEngine;
using UnityEngine.UI;
using TextSpeech;
using UnityEngine.Android;
using TMPro;

public class SampleSpeechToText : MonoBehaviour
{
    public bool isShowPopupAndroid = true;
    public GameObject loading;
    public UnityEngine.UI.Toggle toggleShowPopupAndroid; // Especificamos el namespace
    public TMP_InputField inputLocale;
    public TMP_InputField inputText;
    public float pitch;
    public float rate;

    public TMP_Text txtLocale;
    public TMP_Text txtPitch;
    public TMP_Text txtRate;

    void Start()
    {
        Setting("en-US");
        loading.SetActive(false);
        SpeechToText.Instance.onResultCallback = OnResultSpeech;
#if UNITY_ANDROID
        SpeechToText.Instance.isShowPopupAndroid = isShowPopupAndroid;
        toggleShowPopupAndroid.isOn = isShowPopupAndroid;
        toggleShowPopupAndroid.gameObject.SetActive(true);
        Permission.RequestUserPermission(Permission.Microphone);
#else
        toggleShowPopupAndroid.gameObject.SetActive(false);
#endif
    }

    public void StartRecording()
    {
#if UNITY_EDITOR
#else
        SpeechToText.Instance.StartRecording("Speak any");
#endif
    }

    public void StopRecording()
    {
#if UNITY_EDITOR
        OnResultSpeech("Not support in editor.");
#else
        SpeechToText.Instance.StopRecording();
#endif
#if UNITY_IOS
        loading.SetActive(true);
#endif
    }

    void OnResultSpeech(string _data)
    {
        inputText.text = _data;
#if UNITY_IOS
        loading.SetActive(false);
#endif
    }

    public void OnClickSpeak()
    {
        TextToSpeech.Instance.StartSpeak(inputText.text);
    }

    public void OnClickStopSpeak()
    {
        TextToSpeech.Instance.StopSpeak();
    }

    public void Setting(string code)
    {
        txtLocale.text = "Locale: " + code;
        txtPitch.text = "Pitch: " + pitch;
        txtRate.text = "Rate: " + rate;
        SpeechToText.Instance.Setting(code);
        TextToSpeech.Instance.Setting(code, pitch, rate);
    }

    public void OnClickApply()
    {
        Setting(inputLocale.text);
    }

    public void OnToggleShowAndroidPopupChanged(bool value)
    {
        isShowPopupAndroid = value;
        SpeechToText.Instance.isShowPopupAndroid = isShowPopupAndroid;
    }
}

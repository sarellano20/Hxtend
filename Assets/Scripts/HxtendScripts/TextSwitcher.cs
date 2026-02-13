using UnityEngine;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TextSwitcher : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText;

    [TextArea] public string spanish;
    [TextArea] public string english;
    [TextArea] public string german;
    [TextArea] public string chinese;
    [TextArea] public string french;
    [TextArea] public string portugueseBR;

    private void Start()
    {
        SetSpanish();
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.sKey.wasPressedThisFrame) SetSpanish();
        if (keyboard.eKey.wasPressedThisFrame) SetEnglish();
        if (keyboard.gKey.wasPressedThisFrame) SetGerman();
        if (keyboard.cKey.wasPressedThisFrame) SetChinese();
        if (keyboard.fKey.wasPressedThisFrame) SetFrench();
        if (keyboard.pKey.wasPressedThisFrame) SetPortugueseBR();
#else
        if (Input.GetKeyDown(KeyCode.S)) SetSpanish();
        if (Input.GetKeyDown(KeyCode.E)) SetEnglish();
        if (Input.GetKeyDown(KeyCode.G)) SetGerman();
        if (Input.GetKeyDown(KeyCode.C)) SetChinese();
        if (Input.GetKeyDown(KeyCode.F)) SetFrench();
        if (Input.GetKeyDown(KeyCode.P)) SetPortugueseBR();
#endif
    }

    public void SetSpanish() => targetText.text = spanish;
    public void SetEnglish() => targetText.text = english;
    public void SetGerman() => targetText.text = german;
    public void SetChinese() => targetText.text = chinese;
    public void SetFrench() => targetText.text = french;
    public void SetPortugueseBR() => targetText.text = portugueseBR;
}

using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public sealed class MobileWebGLKeyboard : MonoBehaviour
{
    private const string BridgeName = "MobileWebGLKeyboard";
    private static MobileWebGLKeyboard instance;
    private TMP_InputField activeField;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern bool TMMIsMobileBrowser();

    [DllImport("__Internal")]
    private static extern void TMMOpenMobileKeyboard(string text, int characterLimit, string inputType);

    [DllImport("__Internal")]
    private static extern void TMMCloseMobileKeyboard();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.mobileKeyboardSupport = true;
        var bridge = new GameObject(BridgeName);
        DontDestroyOnLoad(bridge);
        instance = bridge.AddComponent<MobileWebGLKeyboard>();
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
#endif
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        activeField = null;
        WebGLInput.captureAllKeyboardInput = true;
        TMMCloseMobileKeyboard();
#endif
        foreach (TMP_InputField field in FindObjectsOfType<TMP_InputField>(true))
            Attach(field);
    }

    public static void Attach(TMP_InputField field)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (field != null && field.GetComponent<MobileWebGLInputTarget>() == null)
            field.gameObject.AddComponent<MobileWebGLInputTarget>();
#endif
    }

    internal static void Open(TMP_InputField field)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (instance == null || field == null || !TMMIsMobileBrowser()) return;
        instance.activeField = field;
        WebGLInput.captureAllKeyboardInput = false;
        string inputType = field.inputType == TMP_InputField.InputType.Password ? "password" :
            field.keyboardType == TouchScreenKeyboardType.EmailAddress ? "email" : "text";
        TMMOpenMobileKeyboard(field.text, field.characterLimit, inputType);
#endif
    }

    // Called by the HTML input in the WebGL plugin.
    public void SetText(string value)
    {
        if (activeField != null) activeField.text = value;
    }

    public void FinishEditing()
    {
        if (activeField != null) activeField.DeactivateInputField();
        activeField = null;
#if UNITY_WEBGL && !UNITY_EDITOR
        TMMCloseMobileKeyboard();
        WebGLInput.captureAllKeyboardInput = true;
#endif
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
#if UNITY_WEBGL && !UNITY_EDITOR
        TMMCloseMobileKeyboard();
#endif
        if (instance == this) instance = null;
    }
}

public sealed class MobileWebGLInputTarget : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            MobileWebGLKeyboard.Open(GetComponent<TMP_InputField>());
    }
}

using System.Threading.Tasks;
using UnityEngine;
using Vuplex.WebView;

public class HxtendAitrolAutoLogin : MonoBehaviour
{
    [SerializeField] private WebViewPrefab webViewPrefab;
    [SerializeField] private string loginUrl = "http://190.57.138.94/sis_medico/public/login";
    [SerializeField] private string email = "doctor@mail.com";
    [SerializeField] private string password = "123456";
    [SerializeField] private int loginDelayMs = 3000;

    private async void Start()
    {
        await InitializeAndLogin();
    }

    public async Task InitializeAndLogin()
    {
        if (webViewPrefab == null)
            webViewPrefab = GetComponent<WebViewPrefab>();

        if (webViewPrefab == null)
            return;

        await webViewPrefab.WaitUntilInitialized();

        if (webViewPrefab.WebView == null)
            return;

        webViewPrefab.WebView.LoadUrl(loginUrl);

        if (!loginUrl.Contains("/sis_medico/public/login"))
            return;

        await Task.Delay(Mathf.Max(0, loginDelayMs));

        string safeEmail = JavaScriptString(email);
        string safePassword = JavaScriptString(password);
        string jsLogin = $@"
            (function() {{
                const emailInput = document.querySelector('input[name=email]');
                const passwordInput = document.querySelector('input[name=password]');
                const form = document.querySelector('form');
                if (emailInput && passwordInput && form) {{
                    emailInput.value = '{safeEmail}';
                    passwordInput.value = '{safePassword}';
                    emailInput.dispatchEvent(new Event('input', {{ bubbles: true }}));
                    passwordInput.dispatchEvent(new Event('input', {{ bubbles: true }}));
                    form.submit();
                }}
            }})();
        ";

        webViewPrefab.WebView.ExecuteJavaScript(jsLogin);
    }

    private static string JavaScriptString(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("\\", "\\\\").Replace("'", "\\'");
    }
}

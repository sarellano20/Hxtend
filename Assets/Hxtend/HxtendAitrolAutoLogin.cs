public static class HxtendAitrolAutoLogin
{
    public static string LoginScript => LoginScriptSource;

    private const string LoginScriptSource = @"
(() => {
    if (window.__hxtendAitrolLoginPoll) {
        return;
    }

    const setValue = (element, value) => {
        const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
        setter.call(element, value);
        element.dispatchEvent(new Event('input', { bubbles: true }));
        element.dispatchEvent(new Event('change', { bubbles: true }));
    };

    const tryLogin = () => {
        const email = document.querySelector('input[name=""email""]');
        const password = document.querySelector('input[name=""password""]');
        if (!email || !password) {
            return;
        }

        setValue(email, 'doctor@mail.com');
        setValue(password, '*123456*');
        window.clearInterval(window.__hxtendAitrolLoginPoll);
        window.__hxtendAitrolLoginPoll = null;

        const submit = document.getElementsByClassName('btn-acceso')[0] || document.getElementsByTagName('button')[0];
        if (submit) {
            submit.click();
        } else if (password.form) {
            password.form.submit();
        }
    };

    window.__hxtendAitrolLoginPoll = window.setInterval(tryLogin, 120);
    window.setTimeout(() => {
        if (window.__hxtendAitrolLoginPoll) {
            window.clearInterval(window.__hxtendAitrolLoginPoll);
            window.__hxtendAitrolLoginPoll = null;
        }
    }, 15000);
    tryLogin();
})();";
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum HxtendLanguageCode
{
    English,
    Spanish,
    German,
    Italian,
    French,
    Russian,
    Portuguese,
    Chinese,
    Japanese
}

public class HxtendLanguageManager : MonoBehaviour
{
    private const string SavedLanguageKey = "Hxtend.SelectedLanguage";
    private static bool hasRuntimeLanguage;
    private static HxtendLanguageCode runtimeLanguage = HxtendLanguageCode.English;

    public static HxtendLanguageManager Instance { get; private set; }

    [SerializeField] private HxtendLanguageCode currentLanguage = HxtendLanguageCode.English;
    [SerializeField] private bool refreshAllTextOnChange = true;
    [SerializeField] private TMP_FontAsset cjkFontAsset;

    private readonly Dictionary<HxtendLanguageCode, Dictionary<string, string>> translations = new Dictionary<HxtendLanguageCode, Dictionary<string, string>>();

    public event Action<HxtendLanguageCode> LanguageChanged;

    public HxtendLanguageCode CurrentLanguage => currentLanguage;
    public static bool HasSavedLanguage => hasRuntimeLanguage || PlayerPrefs.HasKey(SavedLanguageKey);
    public static HxtendLanguageCode SavedLanguage => ResolveSavedLanguage(HxtendLanguageCode.English);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildTranslations();
        currentLanguage = ResolveSavedLanguage(currentLanguage);
    }

    private void Start()
    {
        RefreshAllText();
    }

    public void SetLanguage(HxtendLanguageCode language)
    {
        currentLanguage = language;
        SaveLanguage(currentLanguage);

        if (refreshAllTextOnChange)
            RefreshAllText();

        LanguageChanged?.Invoke(currentLanguage);
    }

    public void ResetForUniversalLanguageDetection()
    {
        hasRuntimeLanguage = false;
        runtimeLanguage = HxtendLanguageCode.English;
        PlayerPrefs.DeleteKey(SavedLanguageKey);
        PlayerPrefs.Save();

        currentLanguage = HxtendLanguageCode.English;

        if (refreshAllTextOnChange)
            RefreshAllText();

        LanguageChanged?.Invoke(currentLanguage);
    }

    public string Translate(string key)
    {
        if (string.IsNullOrEmpty(key))
            return key;

        if (translations.TryGetValue(currentLanguage, out Dictionary<string, string> table) && table.TryGetValue(key, out string value))
            return value;

        if (translations.TryGetValue(HxtendLanguageCode.English, out Dictionary<string, string> englishTable) && englishTable.TryGetValue(key, out string english))
            return english;

        return key;
    }

    public string Format(string key, params object[] args)
    {
        return string.Format(Translate(key), args);
    }

    public SystemLanguage ToSystemLanguage()
    {
        return ToSystemLanguage(currentLanguage);
    }

    public static SystemLanguage ToSystemLanguage(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish:
                return SystemLanguage.Spanish;
            case HxtendLanguageCode.German:
                return SystemLanguage.German;
            case HxtendLanguageCode.Italian:
                return SystemLanguage.Italian;
            case HxtendLanguageCode.French:
                return SystemLanguage.French;
            case HxtendLanguageCode.Russian:
                return SystemLanguage.Russian;
            case HxtendLanguageCode.Portuguese:
                return SystemLanguage.Portuguese;
            case HxtendLanguageCode.Chinese:
                return SystemLanguage.Chinese;
            case HxtendLanguageCode.Japanese:
                return SystemLanguage.Japanese;
            default:
                return SystemLanguage.English;
        }
    }

    private static HxtendLanguageCode ResolveSavedLanguage(HxtendLanguageCode fallback)
    {
        if (hasRuntimeLanguage)
            return runtimeLanguage;

        if (!PlayerPrefs.HasKey(SavedLanguageKey))
            return fallback;

        return ParseLanguageCodeValue(PlayerPrefs.GetString(SavedLanguageKey), fallback);
    }

    private static void SaveLanguage(HxtendLanguageCode language)
    {
        runtimeLanguage = language;
        hasRuntimeLanguage = true;
        PlayerPrefs.SetString(SavedLanguageKey, ToLanguageCode(language));
        PlayerPrefs.Save();
    }

    public static string ToLanguageCode(HxtendLanguageCode language)
    {
        switch (language)
        {
            case HxtendLanguageCode.Spanish: return "es-ES";
            case HxtendLanguageCode.German: return "de-DE";
            case HxtendLanguageCode.Italian: return "it-IT";
            case HxtendLanguageCode.French: return "fr-FR";
            case HxtendLanguageCode.Russian: return "ru-RU";
            case HxtendLanguageCode.Portuguese: return "pt-PT";
            case HxtendLanguageCode.Chinese: return "zh-CN";
            case HxtendLanguageCode.Japanese: return "ja-JP";
            default: return "en-US";
        }
    }

    public string AndroidLocaleField()
    {
        switch (currentLanguage)
        {
            case HxtendLanguageCode.Spanish:
                return "SPANISH";
            case HxtendLanguageCode.German:
                return "GERMAN";
            case HxtendLanguageCode.Italian:
                return "ITALIAN";
            case HxtendLanguageCode.French:
                return "FRENCH";
            case HxtendLanguageCode.Russian:
                return "ROOT";
            case HxtendLanguageCode.Portuguese:
                return "ROOT";
            case HxtendLanguageCode.Chinese:
                return "CHINESE";
            case HxtendLanguageCode.Japanese:
                return "JAPAN";
            default:
                return "US";
        }
    }

    public string AndroidLanguageTag()
    {
        switch (currentLanguage)
        {
            case HxtendLanguageCode.Spanish:
                return "es-ES";
            case HxtendLanguageCode.German:
                return "de-DE";
            case HxtendLanguageCode.Italian:
                return "it-IT";
            case HxtendLanguageCode.French:
                return "fr-FR";
            case HxtendLanguageCode.Russian:
                return "ru-RU";
            case HxtendLanguageCode.Portuguese:
                return "pt-PT";
            case HxtendLanguageCode.Chinese:
                return "zh-CN";
            case HxtendLanguageCode.Japanese:
                return "ja-JP";
            default:
                return "en-US";
        }
    }

    public string AndroidLanguageCode()
    {
        switch (currentLanguage)
        {
            case HxtendLanguageCode.Spanish:
                return "es";
            case HxtendLanguageCode.German:
                return "de";
            case HxtendLanguageCode.Italian:
                return "it";
            case HxtendLanguageCode.French:
                return "fr";
            case HxtendLanguageCode.Russian:
                return "ru";
            case HxtendLanguageCode.Portuguese:
                return "pt";
            case HxtendLanguageCode.Chinese:
                return "zh";
            case HxtendLanguageCode.Japanese:
                return "ja";
            default:
                return "en";
        }
    }

    public string AndroidCountryCode()
    {
        switch (currentLanguage)
        {
            case HxtendLanguageCode.Spanish:
                return "ES";
            case HxtendLanguageCode.German:
                return "DE";
            case HxtendLanguageCode.Italian:
                return "IT";
            case HxtendLanguageCode.French:
                return "FR";
            case HxtendLanguageCode.Russian:
                return "RU";
            case HxtendLanguageCode.Portuguese:
                return "PT";
            case HxtendLanguageCode.Chinese:
                return "CN";
            case HxtendLanguageCode.Japanese:
                return "JP";
            default:
                return "US";
        }
    }

    public void RefreshAllText()
    {
        HxtendLocalizedText[] localized = FindObjectsOfType<HxtendLocalizedText>(true);
        for (int i = 0; i < localized.Length; i++)
            localized[i].Refresh();

        TMP_Text[] allText = FindObjectsOfType<TMP_Text>(true);
        for (int i = 0; i < allText.Length; i++)
        {
            if (allText[i] == null || allText[i].GetComponent<HxtendLocalizedText>() != null)
                continue;

            ApplyLanguageFont(allText[i]);

            string translated = Translate(allText[i].text);
            if (!string.Equals(translated, allText[i].text, StringComparison.Ordinal))
                allText[i].text = translated;
        }
    }

    public void ApplyLanguageFont(TMP_Text label)
    {
        if (label == null)
            return;

        if ((currentLanguage == HxtendLanguageCode.Chinese || currentLanguage == HxtendLanguageCode.Japanese) && cjkFontAsset != null)
            label.font = cjkFontAsset;
    }

    private void BuildTranslations()
    {
        AddEnglish();
        AddSpanish();
        AddGerman();
        AddItalian();
        AddFrench();
        AddRussian();
        AddChinese();
        AddJapanese();
        AddPortuguese();
    }

    private void Add(HxtendLanguageCode language, string key, string value)
    {
        if (!translations.TryGetValue(language, out Dictionary<string, string> table))
        {
            table = new Dictionary<string, string>();
            translations.Add(language, table);
        }

        table[key] = value;
    }

    private void AddAll(string key, string en, string es, string de, string it, string fr, string ru, string zh)
    {
        Add(HxtendLanguageCode.English, key, en);
        Add(HxtendLanguageCode.Spanish, key, es);
        Add(HxtendLanguageCode.German, key, de);
        Add(HxtendLanguageCode.Italian, key, it);
        Add(HxtendLanguageCode.French, key, fr);
        Add(HxtendLanguageCode.Russian, key, ru);
        Add(HxtendLanguageCode.Chinese, key, zh);
    }

    private void AddEnglish()
    {
        translations[HxtendLanguageCode.English] = new Dictionary<string, string>();
    }

    private void AddSpanish()
    {
        translations[HxtendLanguageCode.Spanish] = new Dictionary<string, string>();
    }

    private void AddGerman()
    {
        translations[HxtendLanguageCode.German] = new Dictionary<string, string>();
    }

    private void AddItalian()
    {
        translations[HxtendLanguageCode.Italian] = new Dictionary<string, string>();
    }

    private void AddFrench()
    {
        translations[HxtendLanguageCode.French] = new Dictionary<string, string>();
    }

    private void AddRussian()
    {
        translations[HxtendLanguageCode.Russian] = new Dictionary<string, string>();
    }

    private void AddJapanese()
    {
        translations[HxtendLanguageCode.Japanese] = new Dictionary<string, string>();

        Add(HxtendLanguageCode.Japanese, "Loading scripts...", "スクリプトを読み込んでいます...");
        Add(HxtendLanguageCode.Japanese, "Loading resources...", "リソースを読み込んでいます...");
        Add(HxtendLanguageCode.Japanese, "Loading APIs...", "API を読み込んでいます...");
        Add(HxtendLanguageCode.Japanese, "Select Language", "言語を選択");
        Add(HxtendLanguageCode.Japanese, "Please select your language", "言語を選択してください");
        Add(HxtendLanguageCode.Japanese, "Language selected", "言語が選択されました");
        Add(HxtendLanguageCode.Japanese, "English", "英語");
        Add(HxtendLanguageCode.Japanese, "Spanish", "スペイン語");
        Add(HxtendLanguageCode.Japanese, "German", "ドイツ語");
        Add(HxtendLanguageCode.Japanese, "Italian", "イタリア語");
        Add(HxtendLanguageCode.Japanese, "French", "フランス語");
        Add(HxtendLanguageCode.Japanese, "Russian", "ロシア語");
        Add(HxtendLanguageCode.Japanese, "Portuguese", "ポルトガル語");
        Add(HxtendLanguageCode.Japanese, "Chinese", "中国語");
        Add(HxtendLanguageCode.Japanese, "Japanese", "日本語");
        Add(HxtendLanguageCode.Japanese, "Selecting language...", "言語を選択しています...");
        Add(HxtendLanguageCode.Japanese, "Setting language", "言語を設定しています");
        Add(HxtendLanguageCode.Japanese, "Preparing voice and resources...", "音声とリソースを準備しています...");
        Add(HxtendLanguageCode.Japanese, "Calibrating language", "言語を調整しています");
        Add(HxtendLanguageCode.Japanese, "Talk to detect idioma", "ゆっくり、はっきり、長い文で話してください");
        Add(HxtendLanguageCode.Japanese, "Select Profile", "プロフィールを選択");
        Add(HxtendLanguageCode.Japanese, "Profiles", "プロフィール");
        Add(HxtendLanguageCode.Japanese, "Loading profiles...", "プロフィールを読み込んでいます...");
        Add(HxtendLanguageCode.Japanese, "No registered profiles", "登録済みプロフィールがありません");
        Add(HxtendLanguageCode.Japanese, "Welcome,\nDr. {0}", "ようこそ、\n{0} 先生");
        Add(HxtendLanguageCode.Japanese, "Welcome,\n{0}", "ようこそ、\n{0}");
        Add(HxtendLanguageCode.Japanese, "WAITING CONNECTION\nPlease connect a processor", "接続待機中\nプロセッサを接続してください");
        Add(HxtendLanguageCode.Japanese, "Monitors connected", "モニター接続済み");
        Add(HxtendLanguageCode.Japanese, "Layout", "レイアウト");
        Add(HxtendLanguageCode.Japanese, "Reset", "リセット");
        Add(HxtendLanguageCode.Japanese, "Settings", "設定");
        Add(HxtendLanguageCode.Japanese, "Aitrol", "Aitrol");
        Add(HxtendLanguageCode.Japanese, "Voice", "音声");
        Add(HxtendLanguageCode.Japanese, "Layout 1", "レイアウト 1");
        Add(HxtendLanguageCode.Japanese, "Layout 2", "レイアウト 2");
        Add(HxtendLanguageCode.Japanese, "Capture", "キャプチャ");
        Add(HxtendLanguageCode.Japanese, "Close", "閉じる");
        Add(HxtendLanguageCode.Japanese, "Close App", "アプリを閉じる");
        Add(HxtendLanguageCode.Japanese, "Stream", "ストリーム");
        Add(HxtendLanguageCode.Japanese, "View", "表示");
        Add(HxtendLanguageCode.Japanese, "Record", "録画");
        Add(HxtendLanguageCode.Japanese, "Stop", "停止");
        Add(HxtendLanguageCode.Japanese, "VOICE SELECTED", "音声が選択されました");
        Add(HxtendLanguageCode.Japanese, "Welcome to Hxtend, your holographic app", "Hxtend へようこそ。あなたのホログラフィックアプリです。");
        Add(HxtendLanguageCode.Japanese, "Please select your profile", "プロフィールを選択してください");
        Add(HxtendLanguageCode.Japanese, "Please connect a processor", "プロセッサを接続してください");
        Add(HxtendLanguageCode.Japanese, "Stream Pairing", "ストリームのペアリング");
        Add(HxtendLanguageCode.Japanese, "Please scan the QR code with your phone camera to pair the stream.", "スマートフォンのカメラで QR コードをスキャンしてストリームをペアリングしてください。");
        Add(HxtendLanguageCode.Japanese, "Point the HXTEND camera at the QR code shown on the HXTEND station.", "HXTEND のカメラを HXTEND ステーションに表示された QR コードへ向けてください。");
        Add(HxtendLanguageCode.Japanese, "Pairing stream...", "ストリームをペアリングしています...");
        Add(HxtendLanguageCode.Japanese, "Stream pairing complete", "ストリームのペアリングが完了しました");
        Add(HxtendLanguageCode.Japanese, "Camera permission is required to scan the QR code.", "QR コードをスキャンするにはカメラ権限が必要です。");
        Add(HxtendLanguageCode.Japanese, "Pair manually", "手動でペアリング");
        Add(HxtendLanguageCode.Japanese, "Would you like to view the tutorial again?", "チュートリアルをもう一度表示しますか？");
        Add(HxtendLanguageCode.Japanese, "Yes", "はい");
        Add(HxtendLanguageCode.Japanese, "No", "いいえ");
        Add(HxtendLanguageCode.Japanese, "STEP 1 OF 2", "ステップ 1 / 2");
        Add(HxtendLanguageCode.Japanese, "STEP 1 OF 1", "ステップ 1 / 1");
        Add(HxtendLanguageCode.Japanese, "STEP 2 OF 2", "ステップ 2 / 2");
        Add(HxtendLanguageCode.Japanese, "Hand Tracking", "ハンドトラッキング");
        Add(HxtendLanguageCode.Japanese, "Move Object", "オブジェクトを動かす");
        Add(HxtendLanguageCode.Japanese, "Place your hands in front and hold them steady for 3 seconds.", "手を前に出して、3 秒間動かさずに保ってください。");
        Add(HxtendLanguageCode.Japanese, "Place your hands in front and hold them steady for three seconds.", "手を前に出して、3 秒間動かさずに保ってください。");
        Add(HxtendLanguageCode.Japanese, "Hold your hands in front of the glasses for 3 seconds.", "メガネの前に手を出して、3 秒間保ってください。");
        Add(HxtendLanguageCode.Japanese, "Hold your hands in front of the glasses for three seconds.", "メガネの前に手を出して、3 秒間保ってください。");
        Add(HxtendLanguageCode.Japanese, "Aim the hand pointer at this panel for 3 seconds.", "ハンドポインターをこのパネルに 3 秒間向けてください。");
        Add(HxtendLanguageCode.Japanese, "Aim the hand pointer at this panel for three seconds.", "ハンドポインターをこのパネルに 3 秒間向けてください。");
        Add(HxtendLanguageCode.Japanese, "Aim the hand pointer at this panel for 4 seconds.", "ハンドポインターをこのパネルに 4 秒間向けてください。");
        Add(HxtendLanguageCode.Japanese, "Aim the hand pointer at this panel for four seconds.", "ハンドポインターをこのパネルに 4 秒間向けてください。");
        Add(HxtendLanguageCode.Japanese, "Pointer detected. Keep aiming at the panel for 3 seconds.", "ポインターを検出しました。このパネルに 3 秒間向け続けてください。");
        Add(HxtendLanguageCode.Japanese, "Pointer detected. Keep aiming at the panel for 4 seconds.", "ポインターを検出しました。このパネルに 4 秒間向け続けてください。");
        Add(HxtendLanguageCode.Japanese, "Pointer detected", "ポインターを検出しました");
        Add(HxtendLanguageCode.Japanese, "Waiting for hand pointer", "ハンドポインターを待っています");
        Add(HxtendLanguageCode.Japanese, "Hand pointer detected. Ready.", "ハンドポインターを検出しました。準備完了です。");
        Add(HxtendLanguageCode.Japanese, "Hand tracking detected. Keep your hands visible for 3 seconds.", "ハンドトラッキングを検出しました。手を 3 秒間見える状態にしてください。");
        Add(HxtendLanguageCode.Japanese, "Hand tracking detected", "ハンドトラッキングを検出しました");
        Add(HxtendLanguageCode.Japanese, "Hands detected. Keep them steady for 3 seconds.", "手を検出しました。3 秒間動かさずに保ってください。");
        Add(HxtendLanguageCode.Japanese, "Hands detected. Ready.", "手を検出しました。準備完了です。");
        Add(HxtendLanguageCode.Japanese, "Join your index finger and thumb to pinch. Move the cube for 3 seconds.", "人差し指と親指を合わせてピンチし、キューブを 3 秒間動かしてください。");
        Add(HxtendLanguageCode.Japanese, "Join your index finger and thumb to pinch. Then move the cube for three seconds.", "人差し指と親指を合わせてピンチし、その後キューブを 3 秒間動かしてください。");
        Add(HxtendLanguageCode.Japanese, "Join index finger and thumb to pinch, then move the cube for 3 seconds.", "人差し指と親指を合わせてピンチし、キューブを 3 秒間動かしてください。");
        Add(HxtendLanguageCode.Japanese, "Object moving. Keep moving it for 3 seconds.", "オブジェクトが動いています。3 秒間動かし続けてください。");
        Add(HxtendLanguageCode.Japanese, "Object movement detected. Ready.", "動きを検出しました。準備完了です。");
        Add(HxtendLanguageCode.Japanese, "Pinch detected", "ピンチを検出しました");
        Add(HxtendLanguageCode.Japanese, "Tutorial Completed", "チュートリアル完了");
        Add(HxtendLanguageCode.Japanese, "Tutorial completed.", "チュートリアルが完了しました。");
        Add(HxtendLanguageCode.Japanese, "Waiting for hands", "手を待っています");
        Add(HxtendLanguageCode.Japanese, "Hands detected", "手を検出しました");
        Add(HxtendLanguageCode.Japanese, "Waiting for movement", "動きを待っています");
        Add(HxtendLanguageCode.Japanese, "Moving object", "オブジェクトを動かしています");
        Add(HxtendLanguageCode.Japanese, "Waiting for cube", "キューブを待っています");
        Add(HxtendLanguageCode.Japanese, "Ready", "準備完了");
    }

    private void AddPortuguese()
    {
        translations[HxtendLanguageCode.Portuguese] = new Dictionary<string, string>();

        Add(HxtendLanguageCode.Portuguese, "Loading scripts...", "Carregando scripts...");
        Add(HxtendLanguageCode.Portuguese, "Loading resources...", "Carregando recursos...");
        Add(HxtendLanguageCode.Portuguese, "Loading APIs...", "Carregando APIs...");
        Add(HxtendLanguageCode.Portuguese, "Select Language", "Selecionar idioma");
        Add(HxtendLanguageCode.Portuguese, "Please select your language", "Por favor, selecione seu idioma");
        Add(HxtendLanguageCode.Portuguese, "Language selected", "Idioma selecionado");
        Add(HxtendLanguageCode.Portuguese, "English", "Inglês");
        Add(HxtendLanguageCode.Portuguese, "Spanish", "Espanhol");
        Add(HxtendLanguageCode.Portuguese, "German", "Alemão");
        Add(HxtendLanguageCode.Portuguese, "Italian", "Italiano");
        Add(HxtendLanguageCode.Portuguese, "French", "Francês");
        Add(HxtendLanguageCode.Portuguese, "Russian", "Russo");
        Add(HxtendLanguageCode.Portuguese, "Portuguese", "Português");
        Add(HxtendLanguageCode.Portuguese, "Selecting language...", "Selecionando idioma...");
        Add(HxtendLanguageCode.Portuguese, "Setting language", "Configurando idioma");
        Add(HxtendLanguageCode.Portuguese, "Preparing voice and resources...", "Preparando voz e recursos...");
        Add(HxtendLanguageCode.Portuguese, "Calibrating language", "Calibrando idioma");
        Add(HxtendLanguageCode.Portuguese, "Select Profile", "Selecionar perfil");
        Add(HxtendLanguageCode.Portuguese, "Profiles", "Perfis");
        Add(HxtendLanguageCode.Portuguese, "Loading profiles...", "Carregando perfis...");
        Add(HxtendLanguageCode.Portuguese, "No registered profiles", "Nenhum perfil registrado");
        Add(HxtendLanguageCode.Portuguese, "Welcome,\nDr. {0}", "Bem-vindo,\nDr. {0}");
        Add(HxtendLanguageCode.Portuguese, "Welcome,\n{0}", "Bem-vindo,\n{0}");
        Add(HxtendLanguageCode.Portuguese, "WAITING CONNECTION\nPlease connect a processor", "AGUARDANDO CONEXÃO\nConecte um processador");
        Add(HxtendLanguageCode.Portuguese, "Monitors connected", "Monitores conectados");
        Add(HxtendLanguageCode.Portuguese, "Layout", "Layout");
        Add(HxtendLanguageCode.Portuguese, "Reset", "Reiniciar");
        Add(HxtendLanguageCode.Portuguese, "Settings", "Configurações");
        Add(HxtendLanguageCode.Portuguese, "Aitrol", "Aitrol");
        Add(HxtendLanguageCode.Portuguese, "Voice", "Voz");
        Add(HxtendLanguageCode.Portuguese, "Layout 1", "Layout 1");
        Add(HxtendLanguageCode.Portuguese, "Layout 2", "Layout 2");
        Add(HxtendLanguageCode.Portuguese, "Capture", "Captura");
        Add(HxtendLanguageCode.Portuguese, "Close", "Fechar");
        Add(HxtendLanguageCode.Portuguese, "Close App", "Fechar app");
        Add(HxtendLanguageCode.Portuguese, "Stream", "Transmitir");
        Add(HxtendLanguageCode.Portuguese, "View", "Ver");
        Add(HxtendLanguageCode.Portuguese, "Record", "Gravar");
        Add(HxtendLanguageCode.Portuguese, "Stop", "Parar");
        Add(HxtendLanguageCode.Portuguese, "VOICE SELECTED", "VOZ SELECIONADA");
        Add(HxtendLanguageCode.Portuguese, "Welcome to Hxtend, your holographic app", "Bem-vindo ao Hxtend, seu aplicativo holográfico");
        Add(HxtendLanguageCode.Portuguese, "Please select your profile", "Por favor, selecione seu perfil");
        Add(HxtendLanguageCode.Portuguese, "Please connect a processor", "Por favor, conecte um processador");
        Add(HxtendLanguageCode.Portuguese, "Stream Pairing", "Emparelhamento do stream");
        Add(HxtendLanguageCode.Portuguese, "Please scan the QR code with your phone camera to pair the stream.", "Escaneie o código QR com a câmera do celular para emparelhar o stream.");
        Add(HxtendLanguageCode.Portuguese, "Point the HXTEND camera at the QR code shown on the HXTEND station.", "Aponte a câmera HXTEND para o código QR mostrado na estação HXTEND.");
        Add(HxtendLanguageCode.Portuguese, "Pairing stream...", "Emparelhando stream...");
        Add(HxtendLanguageCode.Portuguese, "Stream pairing complete", "Emparelhamento do stream concluído");
        Add(HxtendLanguageCode.Portuguese, "Camera permission is required to scan the QR code.", "É necessária permissão da câmera para escanear o código QR.");
        Add(HxtendLanguageCode.Portuguese, "Pair manually", "Emparelhar manualmente");
        Add(HxtendLanguageCode.Portuguese, "Would you like to view the tutorial again?", "Deseja ver o tutorial novamente?");
        Add(HxtendLanguageCode.Portuguese, "Yes", "Sim");
        Add(HxtendLanguageCode.Portuguese, "No", "Não");
        Add(HxtendLanguageCode.Portuguese, "STEP 1 OF 2", "PASSO 1 DE 2");
        Add(HxtendLanguageCode.Portuguese, "STEP 1 OF 1", "PASSO 1 DE 1");
        Add(HxtendLanguageCode.Portuguese, "STEP 2 OF 2", "PASSO 2 DE 2");
        Add(HxtendLanguageCode.Portuguese, "Hand Tracking", "Rastreamento das mãos");
        Add(HxtendLanguageCode.Portuguese, "Move Object", "Mover objeto");
        Add(HxtendLanguageCode.Portuguese, "Place your hands in front and hold them steady for 3 seconds.", "Coloque as mãos à frente e mantenha-as firmes por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Place your hands in front and hold them steady for three seconds.", "Coloque as mãos à frente e mantenha-as firmes por três segundos.");
        Add(HxtendLanguageCode.Portuguese, "Hold your hands in front of the glasses for 3 seconds.", "Mantenha as mãos à frente dos óculos por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Hold your hands in front of the glasses for three seconds.", "Mantenha as mãos à frente dos óculos por três segundos.");
        Add(HxtendLanguageCode.Portuguese, "Aim the hand pointer at this panel for 3 seconds.", "Aponte o cursor da mão para este painel por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Aim the hand pointer at this panel for three seconds.", "Aponte o cursor da mão para este painel por três segundos.");
        Add(HxtendLanguageCode.Portuguese, "Aim the hand pointer at this panel for 4 seconds.", "Aponte o cursor da mão para este painel por 4 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Aim the hand pointer at this panel for four seconds.", "Aponte o cursor da mão para este painel por quatro segundos.");
        Add(HxtendLanguageCode.Portuguese, "Pointer detected. Keep aiming at the panel for 3 seconds.", "Cursor detectado. Continue apontando para o painel por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Pointer detected. Keep aiming at the panel for 4 seconds.", "Cursor detectado. Continue apontando para o painel por 4 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Pointer detected", "Cursor detectado");
        Add(HxtendLanguageCode.Portuguese, "Waiting for hand pointer", "Aguardando cursor da mão");
        Add(HxtendLanguageCode.Portuguese, "Hand pointer detected. Ready.", "Cursor da mão detectado. Pronto.");
        Add(HxtendLanguageCode.Portuguese, "Hand tracking detected. Keep your hands visible for 3 seconds.", "Rastreamento das mãos detectado. Mantenha as mãos visíveis por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Hand tracking detected", "Rastreamento detectado");
        Add(HxtendLanguageCode.Portuguese, "Hands detected. Keep them steady for 3 seconds.", "Mãos detectadas. Mantenha-as firmes por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Hands detected. Ready.", "Mãos detectadas. Pronto.");
        Add(HxtendLanguageCode.Portuguese, "Join your index finger and thumb to pinch. Move the cube for 3 seconds.", "Junte o indicador e o polegar para fazer o pinch. Mova o cubo por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Join your index finger and thumb to pinch. Then move the cube for three seconds.", "Junte o indicador e o polegar para fazer o pinch. Depois mova o cubo por três segundos.");
        Add(HxtendLanguageCode.Portuguese, "Join index finger and thumb to pinch, then move the cube for 3 seconds.", "Junte o indicador e o polegar para fazer o pinch, depois mova o cubo por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Object moving. Keep moving it for 3 seconds.", "Objeto em movimento. Continue movendo por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Object movement detected. Ready.", "Movimento detectado. Pronto.");
        Add(HxtendLanguageCode.Portuguese, "Pinch detected", "Pinch detectado");
        Add(HxtendLanguageCode.Portuguese, "Tutorial Completed", "Tutorial concluído");
        Add(HxtendLanguageCode.Portuguese, "Tutorial completed.", "Tutorial concluído.");
        Add(HxtendLanguageCode.Portuguese, "Waiting for hands", "Aguardando mãos");
        Add(HxtendLanguageCode.Portuguese, "Hands detected", "Mãos detectadas");
        Add(HxtendLanguageCode.Portuguese, "Waiting for movement", "Aguardando movimento");
        Add(HxtendLanguageCode.Portuguese, "Moving object", "Movendo objeto");
        Add(HxtendLanguageCode.Portuguese, "Waiting for cube", "Aguardando cubo");
        Add(HxtendLanguageCode.Portuguese, "Ready", "Pronto");
        Add(HxtendLanguageCode.Portuguese, "Editor preview complete. On HXTEND glasses, this advances after hands are detected for 3 seconds.", "Pré-visualização do editor concluída. No HXTEND, avança após detectar as mãos por 3 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Editor preview complete. On HXTEND glasses, this advances after hands are detected for 4 seconds.", "Pré-visualização do editor concluída. No HXTEND, avança após detectar as mãos por 4 segundos.");
        Add(HxtendLanguageCode.Portuguese, "Editor preview complete. On HXTEND glasses, this advances after moving the cube for 3 seconds.", "Pré-visualização do editor concluída. No HXTEND, avança após mover o cubo por 3 segundos.");
    }

    public HxtendLanguageCode ParseLanguageCode(string code)
    {
        return ParseLanguageCodeValue(code, HxtendLanguageCode.English);
    }

    private static HxtendLanguageCode ParseLanguageCodeValue(string code, HxtendLanguageCode fallback)
    {
        switch ((code ?? "").Trim().ToLowerInvariant())
        {
            case "es":
            case "es-es":
            case "spanish":
                return HxtendLanguageCode.Spanish;
            case "de":
            case "de-de":
            case "german":
                return HxtendLanguageCode.German;
            case "it":
            case "it-it":
            case "italian":
                return HxtendLanguageCode.Italian;
            case "fr":
            case "fr-fr":
            case "french":
                return HxtendLanguageCode.French;
            case "ru":
            case "ru-ru":
            case "russian":
                return HxtendLanguageCode.Russian;
            case "pt":
            case "pt-pt":
            case "pt-br":
            case "portuguese":
                return HxtendLanguageCode.Portuguese;
            case "zh":
            case "zh-cn":
            case "chinese":
                return HxtendLanguageCode.Chinese;
            case "ja":
            case "ja-jp":
            case "japanese":
            case "日本語":
                return HxtendLanguageCode.Japanese;
            default:
                return fallback;
        }
    }

    public void SetLanguageFromCode(string code)
    {
        SetLanguage(ParseLanguageCode(code));
    }

    private void AddChinese()
    {
        translations[HxtendLanguageCode.Chinese] = new Dictionary<string, string>();

        AddAll("Loading scripts...", "Loading scripts...", "Cargando scripts...", "Skripte werden geladen...", "Caricamento script...", "Chargement des scripts...", "Загрузка скриптов...", "正在加载脚本...");
        AddAll("Loading resources...", "Loading resources...", "Cargando recursos...", "Ressourcen werden geladen...", "Caricamento risorse...", "Chargement des ressources...", "Загрузка ресурсов...", "正在加载资源...");
        AddAll("Loading APIs...", "Loading APIs...", "Cargando APIs...", "APIs werden geladen...", "Caricamento API...", "Chargement des API...", "Загрузка API...", "正在加载 API...");
        AddAll("Select Language", "Select Language", "Selecciona idioma", "Sprache auswählen", "Seleziona lingua", "Choisir la langue", "Выберите язык", "选择语言");
        AddAll("Please select your language", "Please select your language", "Por favor selecciona tu idioma", "Bitte wählen Sie Ihre Sprache", "Seleziona la tua lingua", "Veuillez sélectionner votre langue", "Пожалуйста, выберите язык", "请选择您的语言");
        AddAll("Language selected", "Language selected", "Idioma seleccionado", "Sprache ausgewählt", "Lingua selezionata", "Langue sélectionnée", "Язык выбран", "语言已选择");
        AddAll("English", "English", "Inglés", "Englisch", "Inglese", "Anglais", "Английский", "英语");
        AddAll("Spanish", "Spanish", "Español", "Spanisch", "Spagnolo", "Espagnol", "Испанский", "西班牙语");
        AddAll("German", "German", "Alemán", "Deutsch", "Tedesco", "Allemand", "Немецкий", "德语");
        AddAll("Italian", "Italian", "Italiano", "Italienisch", "Italiano", "Italien", "Итальянский", "意大利语");
        AddAll("French", "French", "Francés", "Französisch", "Francese", "Français", "Французский", "法语");
        AddAll("Russian", "Russian", "Ruso", "Russisch", "Russo", "Russe", "Русский", "俄语");
        AddAll("Chinese", "Chinese", "Chino", "Chinesisch", "Cinese", "Chinois", "Китайский", "中文");
        AddAll("Selecting language...", "Selecting language...", "Seleccionando idioma...", "Sprache wird ausgewählt...", "Selezione lingua...", "Sélection de la langue...", "Выбор языка...", "正在选择语言...");
        AddAll("Setting language", "Setting language", "Configurando idioma", "Sprache wird eingestellt", "Impostazione lingua", "Configuration de la langue", "Настройка языка", "正在设置语言");
        AddAll("Preparing voice and resources...", "Preparing voice and resources...", "Preparando voz y recursos...", "Stimme und Ressourcen werden vorbereitet...", "Preparazione voce e risorse...", "Préparation de la voix et des ressources...", "Подготовка голоса и ресурсов...", "正在准备语音和资源...");
        AddAll("Calibrating language", "Calibrating language", "Calibrando idioma", "Sprache kalibrieren", "Calibrazione lingua", "Calibration de la langue", "Калибровка языка", "正在校准语言");
        AddAll("Select Profile", "Select Profile", "Selecciona perfil", "Profil auswählen", "Seleziona profilo", "Choisir le profil", "Выберите профиль", "选择个人资料");
        AddAll("Profiles", "Profiles", "Perfiles", "Profile", "Profili", "Profils", "Профили", "个人资料");
        AddAll("Loading profiles...", "Loading profiles...", "Cargando perfiles...", "Profile werden geladen...", "Caricamento profili...", "Chargement des profils...", "Загрузка профилей...", "正在加载个人资料...");
        AddAll("Welcome,\nDr. {0}", "Welcome,\nDr. {0}", "Bienvenido,\nDr. {0}", "Willkommen,\nDr. {0}", "Benvenuto,\nDr. {0}", "Bienvenue,\nDr. {0}", "Добро пожаловать,\nДоктор {0}", "欢迎,\n{0} 医生");
        AddAll("Welcome,\n{0}", "Welcome,\n{0}", "Bienvenido,\n{0}", "Willkommen,\n{0}", "Benvenuto,\n{0}", "Bienvenue,\n{0}", "Добро пожаловать,\n{0}", "欢迎,\n{0}");
        AddAll("WAITING CONNECTION\nPlease connect a processor", "WAITING CONNECTION\nPlease connect a processor", "ESPERANDO CONEXIÓN\nConecta un procesador", "WARTE AUF VERBINDUNG\nBitte Prozessor verbinden", "IN ATTESA DI CONNESSIONE\nCollega un processore", "EN ATTENTE DE CONNEXION\nVeuillez connecter un processeur", "ОЖИДАНИЕ ПОДКЛЮЧЕНИЯ\nПодключите процессор", "等待连接\n请连接处理器");
        AddAll("Monitors connected", "Monitors connected", "Monitores conectados", "Monitore verbunden", "Monitor connessi", "Moniteurs connectés", "Мониторы подключены", "显示器已连接");
        AddAll("Layout", "Layout", "Diseño", "Layout", "Layout", "Disposition", "Макет", "布局");
        AddAll("Reset", "Reset", "Reiniciar", "Zurücksetzen", "Reset", "Réinitialiser", "Сброс", "重置");
        AddAll("Settings", "Settings", "Ajustes", "Einstellungen", "Impostazioni", "Réglages", "Настройки", "设置");
        AddAll("Aitrol", "Aitrol", "Aitrol", "Aitrol", "Aitrol", "Aitrol", "Aitrol", "Aitrol");
        AddAll("Voice", "Voice", "Voz", "Stimme", "Voce", "Voix", "Голос", "语音");
        AddAll("Layout 1", "Layout 1", "Diseño 1", "Layout 1", "Layout 1", "Disposition 1", "Макет 1", "布局 1");
        AddAll("Layout 2", "Layout 2", "Diseño 2", "Layout 2", "Layout 2", "Disposition 2", "Макет 2", "布局 2");
        AddAll("Capture", "Capture", "Captura", "Aufnahme", "Cattura", "Capture", "Захват", "捕获");
        AddAll("Close", "Close", "Cerrar", "Schließen", "Chiudi", "Fermer", "Закрыть", "关闭");
        AddAll("Close App", "Close App", "Cerrar app", "App schließen", "Chiudi app", "Fermer app", "Закрыть приложение", "关闭应用");
        AddAll("Stream", "Stream", "Transmitir", "Stream", "Stream", "Diffuser", "Стрим", "串流");
        AddAll("View", "View", "Ver", "Ansehen", "Vedi", "Voir", "Вид", "查看");
        AddAll("Record", "Record", "Grabar", "Aufnehmen", "Registra", "Enregistrer", "Запись", "录制");
        AddAll("Stop", "Stop", "Detener", "Stopp", "Stop", "Arrêter", "Стоп", "停止");
        AddAll("VOICE SELECTED", "VOICE SELECTED", "VOZ SELECCIONADA", "SPRACHE AKTIV", "VOCE ATTIVA", "VOIX ACTIVE", "ГОЛОС АКТИВЕН", "语音已选择");
        AddAll("Welcome to Hxtend, your holographic app", "Welcome to Hxtend, your holographic app", "Bienvenido a Hxtend, tu aplicación holográfica", "Willkommen bei Hxtend, deiner holografischen App", "Benvenuto in Hxtend, la tua app olografica", "Bienvenue sur Hxtend, votre application holographique", "Добро пожаловать в Hxtend, ваше голографическое приложение", "欢迎使用 Hxtend，您的全息应用");
        AddAll("Please select your profile", "Please select your profile", "Por favor selecciona tu perfil", "Bitte wählen Sie Ihr Profil", "Seleziona il tuo profilo", "Veuillez sélectionner votre profil", "Пожалуйста, выберите профиль", "请选择您的个人资料");
        AddAll("Please connect a processor", "Please connect a processor", "Por favor conecta un procesador", "Bitte verbinden Sie einen Prozessor", "Collega un processore", "Veuillez connecter un processeur", "Пожалуйста, подключите процессор", "请连接处理器");
        AddAll("Stream Pairing", "Stream Pairing", "Emparejamiento del stream", "Stream-Kopplung", "Abbinamento stream", "Association du stream", "Сопряжение потока", "串流配对");
        AddAll("Please scan the QR code with your phone camera to pair the stream.", "Please scan the QR code with your phone camera to pair the stream.", "Por favor escanea el código QR con la cámara del celular para emparejar el stream.", "Scannen Sie den QR-Code mit der Kamera Ihres Telefons, um den Stream zu koppeln.", "Scansiona il codice QR con la fotocamera del telefono per abbinare lo stream.", "Scannez le code QR avec la caméra du téléphone pour associer le stream.", "Отсканируйте QR-код камерой телефона, чтобы связать поток.", "请使用手机相机扫描二维码以配对串流");
        AddAll("Point the HXTEND camera at the QR code shown on the HXTEND station.", "Point the HXTEND camera at the QR code shown on the HXTEND station.", "Apunta la cámara HXTEND al código QR mostrado en la estación HXTEND.", "Richten Sie die HXTEND-Kamera auf den QR-Code auf der HXTEND-Station.", "Punta la fotocamera HXTEND verso il codice QR mostrato sulla stazione HXTEND.", "Pointez la caméra HXTEND vers le code QR affiché sur la station HXTEND.", "Направьте камеру HXTEND на QR-код на станции HXTEND.", "将 HXTEND 相机对准 HXTEND 工作站上显示的二维码");
        AddAll("Pairing stream...", "Pairing stream...", "Emparejando stream...", "Stream wird gekoppelt...", "Abbinamento stream...", "Association du stream...", "Сопряжение потока...", "正在配对串流...");
        AddAll("Stream pairing complete", "Stream pairing complete", "Emparejamiento del stream completado", "Stream-Kopplung abgeschlossen", "Abbinamento stream completato", "Association du stream terminée", "Сопряжение потока завершено", "串流配对完成");
        AddAll("Camera permission is required to scan the QR code.", "Camera permission is required to scan the QR code.", "Se requiere permiso de cámara para escanear el código QR.", "Zum Scannen des QR-Codes ist die Kameraberechtigung erforderlich.", "È necessaria l'autorizzazione della fotocamera per scansionare il codice QR.", "L'autorisation caméra est nécessaire pour scanner le code QR.", "Для сканирования QR-кода требуется разрешение камеры.", "扫描二维码需要相机权限");
        AddAll("Pair manually", "Pair manually", "Emparejar manualmente", "Manuell koppeln", "Abbina manualmente", "Associer manuellement", "Сопрячь вручную", "手动配对");
        AddAll("Would you like to view the tutorial again?", "Would you like to view the tutorial again?", "¿Deseas ver el tutorial de nuevo?", "Möchten Sie das Tutorial erneut ansehen?", "Vuoi vedere di nuovo il tutorial?", "Voulez-vous revoir le tutoriel ?", "Хотите снова посмотреть обучение?", "是否再次查看教程？");
        AddAll("Yes", "Yes", "Sí", "Ja", "Sì", "Oui", "Да", "是");
        AddAll("No", "No", "No", "Nein", "No", "Non", "Нет", "否");
        AddAll("STEP 1 OF 2", "STEP 1 OF 2", "PASO 1 DE 2", "SCHRITT 1 VON 2", "PASSO 1 DI 2", "ÉTAPE 1 SUR 2", "ШАГ 1 ИЗ 2", "第 1 步，共 2 步");
        AddAll("STEP 1 OF 1", "STEP 1 OF 1", "PASO 1 DE 1", "SCHRITT 1 VON 1", "PASSO 1 DI 1", "ÉTAPE 1 SUR 1", "ШАГ 1 ИЗ 1", "第 1 步，共 1 步");
        AddAll("STEP 2 OF 2", "STEP 2 OF 2", "PASO 2 DE 2", "SCHRITT 2 VON 2", "PASSO 2 DI 2", "ÉTAPE 2 SUR 2", "ШАГ 2 ИЗ 2", "第 2 步，共 2 步");
        AddAll("Hand Tracking", "Hand Tracking", "Seguimiento de manos", "Handtracking", "Tracciamento mani", "Suivi des mains", "Отслеживание рук", "手部追踪");
        AddAll("Move Object", "Move Object", "Mover objeto", "Objekt bewegen", "Muovi oggetto", "Déplacer l'objet", "Переместите объект", "移动物体");
        AddAll("Place your hands in front and hold them steady for 3 seconds.", "Place your hands in front and hold them steady for 3 seconds.", "Pon tus manos al frente y mantenlas quietas por 3 segundos.", "Halten Sie Ihre Hände nach vorne und ruhig für 3 Sekunden.", "Metti le mani davanti e tienile ferme per 3 secondi.", "Placez vos mains devant vous et gardez-les stables pendant 3 secondes.", "Держите руки перед собой неподвижно 3 секунды.", "请将双手放在前方并保持 3 秒");
        AddAll("Place your hands in front and hold them steady for three seconds.", "Place your hands in front and hold them steady for three seconds.", "Pon tus manos al frente y mantenlas quietas por tres segundos.", "Halten Sie Ihre Hände nach vorne und ruhig für drei Sekunden.", "Metti le mani davanti e tienile ferme per tre secondi.", "Placez vos mains devant vous et gardez-les stables pendant trois secondes.", "Держите руки перед собой неподвижно три секунды.", "请将双手放在前方并保持三秒");
        AddAll("Hold your hands in front of the glasses for 3 seconds.", "Hold your hands in front of the glasses for 3 seconds.", "Pon tus manos al frente de las gafas por 3 segundos.", "Halten Sie Ihre Hände 3 Sekunden vor die Brille.", "Tieni le mani davanti agli occhiali per 3 secondi.", "Gardez vos mains devant les lunettes pendant 3 secondes.", "Держите руки перед очками 3 секунды.", "请将双手放在眼镜前方 3 秒");
        AddAll("Hold your hands in front of the glasses for three seconds.", "Hold your hands in front of the glasses for three seconds.", "Pon tus manos al frente de las gafas por tres segundos.", "Halten Sie Ihre Hände drei Sekunden vor die Brille.", "Tieni le mani davanti agli occhiali per tre secondi.", "Gardez vos mains devant les lunettes pendant trois secondes.", "Держите руки перед очками три секунды.", "请将双手放在眼镜前方三秒");
        AddAll("Aim the hand pointer at this panel for 3 seconds.", "Aim the hand pointer at this panel for 3 seconds.", "Apunta el puntero de la mano a este panel por 3 segundos.", "Richten Sie den Handzeiger 3 Sekunden auf dieses Panel.", "Punta il cursore della mano su questo pannello per 3 secondi.", "Visez ce panneau avec le pointeur de la main pendant 3 secondes.", "Направьте указатель руки на эту панель на 3 секунды.", "将手部指针指向此面板 3 秒");
        AddAll("Aim the hand pointer at this panel for three seconds.", "Aim the hand pointer at this panel for three seconds.", "Apunta el puntero de la mano a este panel por tres segundos.", "Richten Sie den Handzeiger drei Sekunden auf dieses Panel.", "Punta il cursore della mano su questo pannello per tre secondi.", "Visez ce panneau avec le pointeur de la main pendant trois secondes.", "Направьте указатель руки на эту панель на три секунды.", "将手部指针指向此面板三秒");
        AddAll("Aim the hand pointer at this panel for 4 seconds.", "Aim the hand pointer at this panel for 4 seconds.", "Apunta el puntero de la mano a este panel por 4 segundos.", "Richten Sie den Handzeiger 4 Sekunden auf dieses Panel.", "Punta il cursore della mano su questo pannello per 4 secondi.", "Visez ce panneau avec le pointeur de la main pendant 4 secondes.", "Направьте указатель руки на эту панель на 4 секунды.", "将手部指针指向此面板 4 秒");
        AddAll("Aim the hand pointer at this panel for four seconds.", "Aim the hand pointer at this panel for four seconds.", "Apunta el puntero de la mano a este panel por cuatro segundos.", "Richten Sie den Handzeiger vier Sekunden auf dieses Panel.", "Punta il cursore della mano su questo pannello per quattro secondi.", "Visez ce panneau avec le pointeur de la main pendant quatre secondes.", "Направьте указатель руки на эту панель на четыре секунды.", "将手部指针指向此面板四秒");
        AddAll("Pointer detected. Keep aiming at the panel for 3 seconds.", "Pointer detected. Keep aiming at the panel for 3 seconds.", "Puntero detectado. Sigue apuntando al panel por 3 segundos.", "Zeiger erkannt. Halten Sie ihn 3 Sekunden auf dem Panel.", "Puntatore rilevato. Continua a puntare il pannello per 3 secondi.", "Pointeur détecté. Gardez-le sur le panneau pendant 3 secondes.", "Указатель обнаружен. Держите его на панели 3 секунды.", "已检测到指针，请继续指向面板 3 秒");
        AddAll("Pointer detected. Keep aiming at the panel for 4 seconds.", "Pointer detected. Keep aiming at the panel for 4 seconds.", "Puntero detectado. Sigue apuntando al panel por 4 segundos.", "Zeiger erkannt. Halten Sie ihn 4 Sekunden auf dem Panel.", "Puntatore rilevato. Continua a puntare il pannello per 4 secondi.", "Pointeur détecté. Gardez-le sur le panneau pendant 4 secondes.", "Указатель обнаружен. Держите его на панели 4 секунды.", "已检测到指针，请继续指向面板 4 秒");
        AddAll("Pointer detected", "Pointer detected", "Puntero detectado", "Zeiger erkannt", "Puntatore rilevato", "Pointeur détecté", "Указатель обнаружен", "已检测到指针");
        AddAll("Waiting for hand pointer", "Waiting for hand pointer", "Esperando puntero de la mano", "Warte auf Handzeiger", "In attesa del puntatore mano", "En attente du pointeur de la main", "Ожидание указателя руки", "等待手部指针");
        AddAll("Hand pointer detected. Ready.", "Hand pointer detected. Ready.", "Puntero de la mano detectado. Listo.", "Handzeiger erkannt. Bereit.", "Puntatore mano rilevato. Pronto.", "Pointeur de la main détecté. Prêt.", "Указатель руки обнаружен. Готово.", "已检测到手部指针，准备就绪");
        AddAll("Hand tracking detected. Keep your hands visible for 3 seconds.", "Hand tracking detected. Keep your hands visible for 3 seconds.", "Seguimiento de manos detectado. Mantén las manos visibles por 3 segundos.", "Handtracking erkannt. Halten Sie die Hände 3 Sekunden sichtbar.", "Tracciamento mani rilevato. Tieni le mani visibili per 3 secondi.", "Suivi des mains détecté. Gardez vos mains visibles pendant 3 secondes.", "Отслеживание рук обнаружено. Держите руки видимыми 3 секунды.", "已检测到手部追踪，请保持双手可见 3 秒");
        AddAll("Hand tracking detected", "Hand tracking detected", "Seguimiento detectado", "Handtracking erkannt", "Tracciamento rilevato", "Suivi détecté", "Отслеживание обнаружено", "已检测到手部追踪");
        AddAll("Hands detected. Keep them steady for 3 seconds.", "Hands detected. Keep them steady for 3 seconds.", "Manos detectadas. Mantenlas quietas por 3 segundos.", "Hände erkannt. Halten Sie sie 3 Sekunden ruhig.", "Mani rilevate. Tienile ferme per 3 secondi.", "Mains détectées. Gardez-les stables pendant 3 secondes.", "Руки обнаружены. Держите их неподвижно 3 секунды.", "已检测到双手，请保持 3 秒");
        AddAll("Hands detected. Ready.", "Hands detected. Ready.", "Manos detectadas. Listo.", "Hände erkannt. Bereit.", "Mani rilevate. Pronto.", "Mains détectées. Prêt.", "Руки обнаружены. Готово.", "已检测到双手，准备就绪");
        AddAll("Join your index finger and thumb to pinch. Move the cube for 3 seconds.", "Join your index finger and thumb to pinch. Move the cube for 3 seconds.", "Junta el índice y el pulgar para hacer pinch. Mueve el cubo por 3 segundos.", "Führen Sie Zeigefinger und Daumen zusammen. Bewegen Sie den Würfel 3 Sekunden.", "Unisci indice e pollice per il pinch. Muovi il cubo per 3 secondi.", "Joignez l'index et le pouce pour pincer. Déplacez le cube pendant 3 secondes.", "Соедините указательный палец и большой палец. Двигайте куб 3 секунды.", "捏合食指和拇指，然后移动方块 3 秒");
        AddAll("Join your index finger and thumb to pinch. Then move the cube for three seconds.", "Join your index finger and thumb to pinch. Then move the cube for three seconds.", "Junta el índice y el pulgar para hacer pinch. Luego mueve el cubo por tres segundos.", "Führen Sie Zeigefinger und Daumen zusammen. Dann bewegen Sie den Würfel drei Sekunden.", "Unisci indice e pollice per il pinch. Poi muovi il cubo per tre secondi.", "Joignez l'index et le pouce pour pincer. Puis déplacez le cube pendant trois secondes.", "Соедините указательный палец и большой палец. Затем двигайте куб три секунды.", "捏合食指和拇指，然后移动方块三秒");
        AddAll("Join index finger and thumb to pinch, then move the cube for 3 seconds.", "Join index finger and thumb to pinch, then move the cube for 3 seconds.", "Junta el índice y el pulgar para hacer pinch, luego mueve el cubo por 3 segundos.", "Führen Sie Zeigefinger und Daumen zusammen, dann bewegen Sie den Würfel 3 Sekunden.", "Unisci indice e pollice per il pinch, poi muovi il cubo per 3 secondi.", "Joignez l'index et le pouce, puis déplacez le cube pendant 3 secondes.", "Соедините указательный палец и большой палец, затем двигайте куб 3 секунды.", "捏合食指和拇指，然后移动方块 3 秒");
        AddAll("Object moving. Keep moving it for 3 seconds.", "Object moving. Keep moving it for 3 seconds.", "Objeto en movimiento. Sigue moviéndolo por 3 segundos.", "Objekt bewegt sich. Bewegen Sie es 3 Sekunden weiter.", "Oggetto in movimento. Continua per 3 secondi.", "Objet en mouvement. Continuez pendant 3 secondes.", "Объект движется. Продолжайте 3 секунды.", "物体正在移动，请继续 3 秒");
        AddAll("Object movement detected. Ready.", "Object movement detected. Ready.", "Movimiento detectado. Listo.", "Bewegung erkannt. Bereit.", "Movimento rilevato. Pronto.", "Mouvement détecté. Prêt.", "Движение обнаружено. Готово.", "已检测到移动，准备就绪");
        AddAll("Pinch detected", "Pinch detected", "Pinch detectado", "Pinch erkannt", "Pinch rilevato", "Pinch détecté", "Пинч обнаружен", "检测到捏合");
        AddAll("Tutorial Completed", "Tutorial Completed", "Tutorial completado", "Tutorial abgeschlossen", "Tutorial completato", "Tutoriel terminé", "Обучение завершено", "教程完成");
        AddAll("Tutorial completed.", "Tutorial completed.", "Tutorial completado.", "Tutorial abgeschlossen.", "Tutorial completato.", "Tutoriel terminé.", "Обучение завершено.", "教程完成");
        AddAll("Waiting for hands", "Waiting for hands", "Esperando manos", "Warte auf Hände", "In attesa delle mani", "En attente des mains", "Ожидание рук", "等待双手");
        AddAll("Hands detected", "Hands detected", "Manos detectadas", "Hände erkannt", "Mani rilevate", "Mains détectées", "Руки обнаружены", "已检测到双手");
        AddAll("Waiting for movement", "Waiting for movement", "Esperando movimiento", "Warte auf Bewegung", "In attesa del movimento", "En attente du mouvement", "Ожидание движения", "等待移动");
        AddAll("Moving object", "Moving object", "Moviendo objeto", "Objekt wird bewegt", "Oggetto in movimento", "Objet en mouvement", "Объект движется", "正在移动物体");
        AddAll("Waiting for cube", "Waiting for cube", "Esperando cubo", "Warte auf Würfel", "In attesa del cubo", "En attente du cube", "Ожидание куба", "等待方块");
        AddAll("Ready", "Ready", "Listo", "Bereit", "Pronto", "Prêt", "Готово", "准备就绪");
        AddAll("Editor preview complete. On HXTEND glasses, this advances after hands are detected for 3 seconds.", "Editor preview complete. On HXTEND glasses, this advances after hands are detected for 3 seconds.", "Vista previa del editor completa. En HXTEND avanza cuando detecta las manos por 3 segundos.", "Editor-Vorschau abgeschlossen. Auf HXTEND geht es nach 3 Sekunden Handerkennung weiter.", "Anteprima editor completata. Su HXTEND avanza dopo 3 secondi di mani rilevate.", "Aperçu éditeur terminé. Sur HXTEND, cela avance après 3 secondes de détection des mains.", "Предпросмотр в редакторе завершен. На HXTEND переход после 3 секунд обнаружения рук.", "编辑器预览完成。在 HXTEND 上，检测双手 3 秒后继续");
        AddAll("Editor preview complete. On HXTEND glasses, this advances after hands are detected for 4 seconds.", "Editor preview complete. On HXTEND glasses, this advances after hands are detected for 4 seconds.", "Vista previa del editor completa. En HXTEND avanza cuando detecta las manos por 4 segundos.", "Editor-Vorschau abgeschlossen. Auf HXTEND geht es nach 4 Sekunden Handerkennung weiter.", "Anteprima editor completata. Su HXTEND avanza dopo 4 secondi di mani rilevate.", "Aperçu éditeur terminé. Sur HXTEND, cela avance après 4 secondes de détection des mains.", "Предпросмотр в редакторе завершен. На HXTEND переход после 4 секунд обнаружения рук.", "编辑器预览完成。在 HXTEND 上，检测双手 4 秒后继续");
        AddAll("Editor preview complete. On HXTEND glasses, this advances after moving the cube for 3 seconds.", "Editor preview complete. On HXTEND glasses, this advances after moving the cube for 3 seconds.", "Vista previa del editor completa. En HXTEND avanza después de mover el cubo por 3 segundos.", "Editor-Vorschau abgeschlossen. Auf HXTEND geht es nach 3 Sekunden Würfelbewegung weiter.", "Anteprima editor completata. Su HXTEND avanza dopo aver mosso il cubo per 3 secondi.", "Aperçu éditeur terminé. Sur HXTEND, cela avance après 3 secondes de déplacement du cube.", "Предпросмотр в редакторе завершен. На HXTEND переход после движения куба 3 секунды.", "编辑器预览完成。在 HXTEND 上，移动方块 3 秒后继续");
    }
}

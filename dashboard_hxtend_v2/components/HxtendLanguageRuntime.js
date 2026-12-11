import React from "react";
import { HXTEND_LANGUAGES } from "../utils/hxtendClientSync";

const TEXTS = {
  "en-US": {},
  "es-ES": {
    "Holographic Monitor Control System": "Sistema de Control de Monitores Holográficos",
    "Centralized platform designed for the management, supervision, and control of holographic monitors in advanced visualization environments.": "Plataforma centralizada para gestionar, supervisar y controlar monitores holográficos en entornos avanzados de visualización.",
    "Initializing access...": "Inicializando acceso...",
    "Welcome back": "Bienvenido",
    "Sign in to access the holographic monitor management and control panel.": "Inicia sesión para acceder al panel de control de monitores holográficos.",
    "Email Address": "Correo electrónico",
    "Password": "Contraseña",
    "Remember me": "Recordarme",
    "Forgot password?": "Olvidé mi contraseña",
    "Sign In": "Iniciar sesión",
    "Sign Up": "Crear cuenta",
    "Dashboard": "Panel",
    "Account Profile": "Perfil de cuenta",
    "Upload photo": "Subir foto",
    "Remove photo": "Quitar foto",
    "Mobile Stream Viewer": "Visor móvil de stream",
    "Select a stream": "Selecciona un stream",
    "Waiting for stream...": "Esperando stream...",
    "Monitors": "Monitores",
    "Other Devices": "Otros dispositivos",
    "Connected": "Conectado",
    "Disconnected": "Desconectado",
    "Procedure setup": "Configuración del procedimiento",
    "Procedure name": "Nombre del procedimiento",
    "Monitor 1 procedure": "Procedimiento del Monitor 1",
    "Monitor 2 procedure": "Procedimiento del Monitor 2",
    "Save procedures": "Guardar procedimientos",
    "Create account": "Crear cuenta",
    "Register a new user to access the holographic monitor platform.": "Registra un nuevo usuario para acceder a la plataforma de monitores holográficos.",
    "Full Name": "Nombre completo",
    "Profile photo": "Foto de perfil",
  },
  "de-DE": {
    "Welcome back": "Willkommen zurück",
    "Sign In": "Anmelden",
    "Sign Up": "Konto erstellen",
    "Password": "Passwort",
    "Dashboard": "Dashboard",
    "Account Profile": "Kontoprofil",
    "Upload photo": "Foto hochladen",
    "Remove photo": "Foto entfernen",
    "Waiting for stream...": "Warte auf Stream...",
  },
  "it-IT": {
    "Welcome back": "Bentornato",
    "Sign In": "Accedi",
    "Sign Up": "Crea account",
    "Password": "Password",
    "Dashboard": "Dashboard",
    "Account Profile": "Profilo account",
    "Upload photo": "Carica foto",
    "Remove photo": "Rimuovi foto",
    "Waiting for stream...": "In attesa dello stream...",
  },
  "fr-FR": {
    "Welcome back": "Bon retour",
    "Sign In": "Se connecter",
    "Sign Up": "Créer un compte",
    "Password": "Mot de passe",
    "Dashboard": "Tableau de bord",
    "Account Profile": "Profil du compte",
    "Upload photo": "Téléverser photo",
    "Remove photo": "Retirer photo",
    "Waiting for stream...": "En attente du flux...",
  },
  "ru-RU": {
    "Welcome back": "С возвращением",
    "Sign In": "Войти",
    "Sign Up": "Создать аккаунт",
    "Password": "Пароль",
    "Dashboard": "Панель",
    "Account Profile": "Профиль",
    "Upload photo": "Загрузить фото",
    "Remove photo": "Удалить фото",
    "Waiting for stream...": "Ожидание потока...",
  },
  "pt-PT": {
    "Holographic Monitor Control System": "Sistema de Controle de Monitores Holográficos",
    "Centralized platform designed for the management, supervision, and control of holographic monitors in advanced visualization environments.": "Plataforma centralizada para gestão, supervisão e controle de monitores holográficos em ambientes avançados de visualização.",
    "Initializing access...": "Inicializando acesso...",
    "Welcome back": "Bem-vindo de volta",
    "Sign in to access the holographic monitor management and control panel.": "Inicie sessão para acessar o painel de controle de monitores holográficos.",
    "Email Address": "Email",
    "Password": "Senha",
    "Remember me": "Lembrar-me",
    "Forgot password?": "Esqueceu a senha?",
    "Sign In": "Entrar",
    "Sign Up": "Criar conta",
    "Dashboard": "Painel",
    "Account Profile": "Perfil da conta",
    "Upload photo": "Enviar foto",
    "Remove photo": "Remover foto",
    "Mobile Stream Viewer": "Visualizador móvel de stream",
    "Select a stream": "Selecione um stream",
    "Waiting for stream...": "Aguardando stream...",
    "Monitors": "Monitores",
    "Other Devices": "Outros dispositivos",
    "Connected": "Conectado",
    "Disconnected": "Desconectado",
    "Procedure setup": "Configuração do procedimento",
    "Procedure name": "Nome do procedimento",
    "Monitor 1 procedure": "Procedimento do Monitor 1",
    "Monitor 2 procedure": "Procedimento do Monitor 2",
    "Save procedures": "Salvar procedimentos",
    "Create account": "Criar conta",
    "Register a new user to access the holographic monitor platform.": "Registre um novo usuário para acessar a plataforma de monitores holográficos.",
    "Full Name": "Nome completo",
    "Profile photo": "Foto de perfil",
  },
};

const ORIGINAL_TEXT = new WeakMap();
const ORIGINAL_ATTRS = new WeakMap();

function getBrowserLocalStorage() {
  if (typeof window === "undefined" || !window.localStorage) return null;

  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

function getLocalStorageItem(key, fallback = "") {
  const storage = getBrowserLocalStorage();
  if (!storage) return fallback;

  try {
    return storage.getItem(key) || fallback;
  } catch {
    return fallback;
  }
}

function setLocalStorageItem(key, value) {
  const storage = getBrowserLocalStorage();
  if (!storage) return;

  try {
    storage.setItem(key, value);
  } catch {
    // Storage can be disabled in embedded browsers.
  }
}

const EXTENDED_TEXTS = {
  "es-ES": {
    "Holographic Monitor Control": "Control de Monitores Holográficos",
    "Control holographic monitors": "Controla monitores holográficos",
    "Optimized monitor management": "Gestión optimizada de monitores",
    "Create account": "Crear cuenta",
    "Register a new user to access the holographic monitor platform.": "Registra un nuevo usuario para acceder a la plataforma de monitores holográficos.",
    "Already have an account?": "¿Ya tienes una cuenta?",
    "Profile photo": "Foto de perfil",
    "Upload photo": "Subir foto",
    "Remove photo": "Quitar foto",
    "Full Name": "Nombre completo",
    "Organization": "Organización",
    "Account Information": "Información de la cuenta",
    "HXTEND Account": "Cuenta HXTEND",
    "HXTEND Plan": "Plan HXTEND",
    "Upgrade Plan": "Mejorar plan",
    "Choose your HXTEND plan": "Elige tu plan HXTEND",
    "Profile Manager": "Gestor de perfiles",
    "Manage the doctor profiles shown inside HxtendXR.": "Gestiona los perfiles de doctores que se muestran en HxtendXR.",
    "Refresh profiles": "Actualizar perfiles",
    "No doctor profiles registered yet.": "Aún no hay perfiles de doctores registrados.",
    "Delete profile": "Eliminar perfil",
    "Delete": "Eliminar",
    "Cancel": "Cancelar",
    "Back to dashboard": "Volver al panel",
    "Monitors": "Monitores",
    "Other Devices": "Otros dispositivos",
    "XREAL Devices": "Dispositivos XREAL",
    "Connected": "Conectado",
    "Disconnected": "Desconectado",
    "Waiting for signal": "Esperando señal",
    "Preview unavailable": "Vista previa no disponible",
    "Procedure setup": "Configuración del procedimiento",
    "Procedure name": "Nombre del procedimiento",
    "Monitor 1 procedure": "Procedimiento del Monitor 1",
    "Monitor 2 procedure": "Procedimiento del Monitor 2",
    "Save procedures": "Guardar procedimientos",
    "Later": "Más tarde",
    "Mobile Stream Viewer": "Visor móvil de stream",
    "Join dashboard": "Conectar al panel",
    "Device name": "Nombre del dispositivo",
    "Connect device": "Conectar dispositivo",
    "Select a stream": "Selecciona un stream",
    "Tap to open stream": "Toca para abrir el stream",
    "Waiting connection": "Esperando conexión",
    "Change": "Cambiar",
    "Fullscreen": "Pantalla completa",
  },
  "de-DE": {
    "Holographic Monitor Control": "Holografische Monitorsteuerung",
    "Create account": "Konto erstellen",
    "Register a new user to access the holographic monitor platform.": "Registrieren Sie einen neuen Benutzer für die holografische Monitorplattform.",
    "Already have an account?": "Sie haben bereits ein Konto?",
    "Profile photo": "Profilfoto",
    "Full Name": "Vollständiger Name",
    "Email Address": "E-Mail-Adresse",
    "Organization": "Organisation",
    "Account Information": "Kontoinformationen",
    "HXTEND Plan": "HXTEND-Plan",
    "Upgrade Plan": "Plan aktualisieren",
    "Profile Manager": "Profilverwaltung",
    "Manage the doctor profiles shown inside HxtendXR.": "Verwalten Sie die Arztprofile, die in HxtendXR angezeigt werden.",
    "Refresh profiles": "Profile aktualisieren",
    "No doctor profiles registered yet.": "Noch keine Arztprofile registriert.",
    "Delete profile": "Profil löschen",
    "Delete": "Löschen",
    "Cancel": "Abbrechen",
    "Back to dashboard": "Zurück zum Dashboard",
    "Monitors": "Monitore",
    "Other Devices": "Andere Geräte",
    "XREAL Devices": "XREAL-Geräte",
    "Connected": "Verbunden",
    "Disconnected": "Getrennt",
    "Waiting for signal": "Warten auf Signal",
    "Procedure setup": "Prozedur einrichten",
    "Procedure name": "Name der Prozedur",
    "Monitor 1 procedure": "Prozedur Monitor 1",
    "Monitor 2 procedure": "Prozedur Monitor 2",
    "Save procedures": "Prozeduren speichern",
    "Later": "Später",
    "Join dashboard": "Mit Dashboard verbinden",
    "Device name": "Gerätename",
    "Connect device": "Gerät verbinden",
    "Select a stream": "Stream auswählen",
    "Change": "Ändern",
    "Fullscreen": "Vollbild",
  },
  "it-IT": {
    "Holographic Monitor Control": "Controllo monitor olografici",
    "Create account": "Crea account",
    "Register a new user to access the holographic monitor platform.": "Registra un nuovo utente per accedere alla piattaforma dei monitor olografici.",
    "Already have an account?": "Hai già un account?",
    "Profile photo": "Foto profilo",
    "Full Name": "Nome completo",
    "Email Address": "Indirizzo email",
    "Organization": "Organizzazione",
    "Account Information": "Informazioni account",
    "HXTEND Plan": "Piano HXTEND",
    "Upgrade Plan": "Aggiorna piano",
    "Profile Manager": "Gestione profili",
    "Manage the doctor profiles shown inside HxtendXR.": "Gestisci i profili medici mostrati in HxtendXR.",
    "Refresh profiles": "Aggiorna profili",
    "No doctor profiles registered yet.": "Nessun profilo medico registrato.",
    "Delete profile": "Elimina profilo",
    "Delete": "Elimina",
    "Cancel": "Annulla",
    "Back to dashboard": "Torna alla dashboard",
    "Monitors": "Monitor",
    "Other Devices": "Altri dispositivi",
    "XREAL Devices": "Dispositivi XREAL",
    "Connected": "Connesso",
    "Disconnected": "Disconnesso",
    "Waiting for signal": "In attesa del segnale",
    "Procedure setup": "Configurazione procedura",
    "Procedure name": "Nome procedura",
    "Monitor 1 procedure": "Procedura monitor 1",
    "Monitor 2 procedure": "Procedura monitor 2",
    "Save procedures": "Salva procedure",
    "Later": "Più tardi",
    "Join dashboard": "Connetti alla dashboard",
    "Device name": "Nome dispositivo",
    "Connect device": "Connetti dispositivo",
    "Select a stream": "Seleziona uno stream",
    "Change": "Cambia",
    "Fullscreen": "Schermo intero",
  },
  "fr-FR": {
    "Holographic Monitor Control": "Contrôle des moniteurs holographiques",
    "Create account": "Créer un compte",
    "Register a new user to access the holographic monitor platform.": "Enregistrez un nouvel utilisateur pour accéder à la plateforme de moniteurs holographiques.",
    "Already have an account?": "Vous avez déjà un compte ?",
    "Profile photo": "Photo de profil",
    "Full Name": "Nom complet",
    "Email Address": "Adresse e-mail",
    "Organization": "Organisation",
    "Account Information": "Informations du compte",
    "HXTEND Plan": "Forfait HXTEND",
    "Upgrade Plan": "Améliorer le forfait",
    "Profile Manager": "Gestionnaire de profils",
    "Manage the doctor profiles shown inside HxtendXR.": "Gérez les profils de médecins affichés dans HxtendXR.",
    "Refresh profiles": "Actualiser les profils",
    "No doctor profiles registered yet.": "Aucun profil de médecin enregistré.",
    "Delete profile": "Supprimer le profil",
    "Delete": "Supprimer",
    "Cancel": "Annuler",
    "Back to dashboard": "Retour au tableau de bord",
    "Monitors": "Moniteurs",
    "Other Devices": "Autres appareils",
    "XREAL Devices": "Appareils XREAL",
    "Connected": "Connecté",
    "Disconnected": "Déconnecté",
    "Waiting for signal": "En attente du signal",
    "Procedure setup": "Configuration de la procédure",
    "Procedure name": "Nom de la procédure",
    "Monitor 1 procedure": "Procédure moniteur 1",
    "Monitor 2 procedure": "Procédure moniteur 2",
    "Save procedures": "Enregistrer les procédures",
    "Later": "Plus tard",
    "Join dashboard": "Connecter au tableau de bord",
    "Device name": "Nom de l'appareil",
    "Connect device": "Connecter l'appareil",
    "Select a stream": "Sélectionner un flux",
    "Change": "Changer",
    "Fullscreen": "Plein écran",
  },
  "ru-RU": {
    "Holographic Monitor Control": "Управление голографическими мониторами",
    "Create account": "Создать аккаунт",
    "Register a new user to access the holographic monitor platform.": "Зарегистрируйте нового пользователя для доступа к платформе голографических мониторов.",
    "Already have an account?": "Уже есть аккаунт?",
    "Profile photo": "Фото профиля",
    "Full Name": "Полное имя",
    "Email Address": "Электронная почта",
    "Organization": "Организация",
    "Account Information": "Информация аккаунта",
    "HXTEND Plan": "План HXTEND",
    "Upgrade Plan": "Обновить план",
    "Profile Manager": "Управление профилями",
    "Manage the doctor profiles shown inside HxtendXR.": "Управляйте профилями врачей, отображаемыми в HxtendXR.",
    "Refresh profiles": "Обновить профили",
    "No doctor profiles registered yet.": "Профили врачей еще не зарегистрированы.",
    "Delete profile": "Удалить профиль",
    "Delete": "Удалить",
    "Cancel": "Отмена",
    "Back to dashboard": "Назад к панели",
    "Monitors": "Мониторы",
    "Other Devices": "Другие устройства",
    "XREAL Devices": "Устройства XREAL",
    "Connected": "Подключено",
    "Disconnected": "Отключено",
    "Waiting for signal": "Ожидание сигнала",
    "Procedure setup": "Настройка процедуры",
    "Procedure name": "Название процедуры",
    "Monitor 1 procedure": "Процедура монитора 1",
    "Monitor 2 procedure": "Процедура монитора 2",
    "Save procedures": "Сохранить процедуры",
    "Later": "Позже",
    "Join dashboard": "Подключиться к панели",
    "Device name": "Имя устройства",
    "Connect device": "Подключить устройство",
    "Select a stream": "Выбрать поток",
    "Change": "Изменить",
    "Fullscreen": "Во весь экран",
  },
  "pt-PT": {
    "Holographic Monitor Control": "Controle de Monitores Holográficos",
    "Profile Manager": "Gestor de perfis",
    "Manage the doctor profiles shown inside HxtendXR.": "Gerencie os perfis de médicos exibidos no HxtendXR.",
    "Refresh profiles": "Atualizar perfis",
    "No doctor profiles registered yet.": "Ainda não há perfis de médicos registrados.",
    "Delete profile": "Excluir perfil",
    "Delete": "Excluir",
    "Cancel": "Cancelar",
    "Back to dashboard": "Voltar ao painel",
    "XREAL Devices": "Dispositivos XREAL",
    "Waiting for signal": "Aguardando sinal",
    "Procedure setup": "Configuração do procedimento",
    "Later": "Mais tarde",
    "Join dashboard": "Conectar ao painel",
    "Device name": "Nome do dispositivo",
    "Connect device": "Conectar dispositivo",
    "Change": "Alterar",
    "Fullscreen": "Tela cheia",
  },
};

Object.entries(EXTENDED_TEXTS).forEach(([language, entries]) => {
  TEXTS[language] = {
    ...(TEXTS[language] || {}),
    ...entries,
  };
});

function translateText(value, language) {
  const trimmed = String(value || "").trim();
  if (!trimmed) return value;
  return TEXTS[language]?.[trimmed] || TEXTS["en-US"]?.[trimmed] || value;
}

function applyDocumentLanguage(language) {
  if (typeof document === "undefined") return;
  document.documentElement.lang = language;

  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);

  nodes.forEach((node) => {
    const parent = node.parentElement;
    if (!parent || ["SCRIPT", "STYLE", "TEXTAREA"].includes(parent.tagName)) return;
    if (!ORIGINAL_TEXT.has(node)) {
      ORIGINAL_TEXT.set(node, node.nodeValue);
    }
    const original = ORIGINAL_TEXT.get(node);
    const next = translateText(original, language);
    if (next !== node.nodeValue) node.nodeValue = next;
  });

  document
    .querySelectorAll("[placeholder], [aria-label], [title]")
    .forEach((node) => {
      ["placeholder", "aria-label", "title"].forEach((attr) => {
        if (!node.hasAttribute(attr)) return;

        let attrMap = ORIGINAL_ATTRS.get(node);
        if (!attrMap) {
          attrMap = {};
          ORIGINAL_ATTRS.set(node, attrMap);
        }

        if (!attrMap[attr]) {
          attrMap[attr] = node.getAttribute(attr);
        }

        const next = translateText(attrMap[attr], language);
        if (next !== node.getAttribute(attr)) {
          node.setAttribute(attr, next);
        }
      });
    });
}

export default function HxtendLanguageRuntime() {
  const [language, setLanguage] = React.useState("en-US");

  React.useEffect(() => {
    let disposed = false;

    const loadLanguage = async () => {
      const next = getLocalStorageItem("hxtend.language", "en-US");
      if (!disposed) setLanguage(next);
    };

    loadLanguage();
    const handleStorage = () => loadLanguage();
    const handleLanguageChanged = (event) => {
      const next = event?.detail || getLocalStorageItem("hxtend.language", "en-US");
      if (!disposed) setLanguage(next);
    };
    window.addEventListener("storage", handleStorage);
    window.addEventListener("hxtend-language-changed", handleLanguageChanged);
    const interval = setInterval(loadLanguage, 500);
    return () => {
      disposed = true;
      window.removeEventListener("storage", handleStorage);
      window.removeEventListener("hxtend-language-changed", handleLanguageChanged);
      clearInterval(interval);
    };
  }, []);

  React.useEffect(() => {
    applyDocumentLanguage(language);
    const observer = new MutationObserver(() => applyDocumentLanguage(language));
    observer.observe(document.body, { childList: true, subtree: true, characterData: true });
    return () => observer.disconnect();
  }, [language]);

  React.useEffect(() => {
    window.__HXTEND_SET_LANGUAGE__ = async (nextLanguage) => {
      if (!HXTEND_LANGUAGES.some((item) => item.code === nextLanguage)) return;
      setLocalStorageItem("hxtend.language", nextLanguage);
      setLanguage(nextLanguage);
      window.dispatchEvent(new CustomEvent("hxtend-language-changed", { detail: nextLanguage }));
    };
  }, []);

  return null;
}

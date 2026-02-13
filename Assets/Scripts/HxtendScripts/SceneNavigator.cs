// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.MixedReality.Toolkit.SceneSystem;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Microsoft.MixedReality.Toolkit.Extensions.SceneTransitions
{
    /// <summary>
    /// Utility class to navigate between specific scenes using buttons with onClick() functionality.
    /// Based on LoadContentScene but extended for multiple scene navigation.
    /// </summary>
    [AddComponentMenu("Scripts/MRTK/Extensions/SceneNavigator")]
    public class SceneNavigator : MonoBehaviour
    {
        [System.Serializable]
        public class SceneButton
        {
            [Header("Scene Configuration")]
            public string sceneName;
            public SceneInfo sceneInfo = SceneInfo.Empty;
            
            [Header("Button Configuration")]
            public Button navigationButton;
            public string buttonLabel = "Go to Scene";
            
            [Header("Load Settings")]
            public LoadSceneMode loadMode = LoadSceneMode.Single;
        }

        [Header("Scene Names Configuration")]
        [SerializeField]
        private string profileSceneName = "ProfileScene";
        [SerializeField]
        private string mainMenuSceneName = "MainMenu";
        [SerializeField]
        private string settingsSceneName = "Settings";
        [SerializeField]
        private string gameplaySceneName = "Gameplay";
        [SerializeField]
        private string scene1Name = "Profiles";
        [SerializeField]
        private string scene2Name = "Scene2";
        [SerializeField]
        private string scene3Name = "Scene3";
        [SerializeField]
        private string scene4Name = "Scene4";
        [SerializeField]
        private string scene5Name = "Scene5";

        [Header("Scene Navigation Settings")]
        [SerializeField]
        private List<SceneButton> sceneButtons = new List<SceneButton>();
        
        [Header("General Settings")]
        [SerializeField]
        private LoadSceneMode defaultLoadSceneMode = LoadSceneMode.Single;
        
        [SerializeField]
        private bool initializeOnStart = true;

        private static readonly ProfilerMarker LoadScenePerfMarker = new ProfilerMarker("[MRTK] SceneNavigator.LoadScene");

        private void Start()
        {
            if (initializeOnStart)
            {
                InitializeButtons();
            }
        }

        /// <summary>
        /// Initialize all buttons with their respective onClick events
        /// </summary>
        public void InitializeButtons()
        {
            foreach (var sceneButton in sceneButtons)
            {
                if (sceneButton.navigationButton != null)
                {
                    // Remove any existing listeners to avoid duplicates
                    sceneButton.navigationButton.onClick.RemoveAllListeners();
                    
                    // Add the onClick listener for this specific scene
                    sceneButton.navigationButton.onClick.AddListener(() => LoadSpecificScene(sceneButton));
                    
                    // Update button text if it has a Text component
                    var buttonText = sceneButton.navigationButton.GetComponentInChildren<Text>();
                    if (buttonText != null)
                    {
                        buttonText.text = sceneButton.buttonLabel;
                    }
                }
            }
        }

        /// <summary>
        /// Load a specific scene based on SceneButton configuration
        /// </summary>
        /// <param name="sceneButton">The scene button configuration to load</param>
        public void LoadSpecificScene(SceneButton sceneButton)
        {
            if (sceneButton == null)
            {
                Debug.LogWarning("SceneButton is null!");
                return;
            }

            string sceneToLoad = !string.IsNullOrEmpty(sceneButton.sceneName) ? 
                               sceneButton.sceneName : 
                               sceneButton.sceneInfo.Name;

            if (string.IsNullOrEmpty(sceneToLoad))
            {
                Debug.LogWarning("No scene name specified!");
                return;
            }

            LoadSceneByName(sceneToLoad, sceneButton.loadMode);
        }

        /// <summary>
        /// Load a scene by name with specified load mode
        /// </summary>
        /// <param name="sceneName">Name of the scene to load</param>
        /// <param name="loadMode">How to load the scene</param>
        public void LoadSceneByName(string sceneName, LoadSceneMode loadMode = LoadSceneMode.Single)
        {
            using (LoadScenePerfMarker.Auto())
            {
                ISceneTransitionService transitions = MixedRealityToolkit.Instance.GetService<ISceneTransitionService>();
                
                if (transitions != null && transitions.TransitionInProgress)
                {
                    Debug.LogWarning("Scene transition already in progress!");
                    return;
                }

                if (transitions != null)
                {
                    // Use scene transition service if available
                    transitions.DoSceneTransition(() => CoreServices.SceneSystem.LoadContent(sceneName, loadMode));
                }
                else
                {
                    // Fallback to Unity's scene management
                    Debug.LogWarning("Scene Transition Service not available, using Unity SceneManager");
                    SceneManager.LoadScene(sceneName, loadMode);
                }
            }
        }

        /// <summary>
        /// Quick method to load scene by index (for onClick events in Inspector)
        /// </summary>
        /// <param name="sceneIndex">Index of the scene in the sceneButtons list</param>
        public void LoadSceneByIndex(int sceneIndex)
        {
            if (sceneIndex >= 0 && sceneIndex < sceneButtons.Count)
            {
                LoadSpecificScene(sceneButtons[sceneIndex]);
            }
            else
            {
                Debug.LogWarning($"Scene index {sceneIndex} is out of range!");
            }
        }

        // ===========================================
        // MÉTODOS ESPECÍFICOS PARA onClick() EVENTS
        // ===========================================

        /// <summary>
        /// Load the profile scene - Use this method in onClick() events
        /// </summary>
        public void LoadProfileScene()
        {
            LoadSceneByName(profileSceneName, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load the main menu scene - Use this method in onClick() events
        /// </summary>
        public void LoadMainMenuScene()
        {
            LoadSceneByName(mainMenuSceneName, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load the settings scene - Use this method in onClick() events
        /// </summary>
        public void LoadSettingsScene()
        {
            LoadSceneByName(settingsSceneName, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load the gameplay scene - Use this method in onClick() events
        /// </summary>
        public void LoadGameplayScene()
        {
            LoadSceneByName(gameplaySceneName, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load scene 1 - Use this method in onClick() events
        /// </summary>
        public void LoadScene1()
        {
            LoadSceneByName(scene1Name, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load scene 2 - Use this method in onClick() events
        /// </summary>
        public void LoadScene2()
        {
            LoadSceneByName(scene2Name, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load scene 3 - Use this method in onClick() events
        /// </summary>
        public void LoadScene3()
        {
            LoadSceneByName(scene3Name, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load scene 4 - Use this method in onClick() events
        /// </summary>
        public void LoadScene4()
        {
            LoadSceneByName(scene4Name, defaultLoadSceneMode);
        }

        /// <summary>
        /// Load scene 5 - Use this method in onClick() events
        /// </summary>
        public void LoadScene5()
        {
            LoadSceneByName(scene5Name, defaultLoadSceneMode);
        }

        /// <summary>
        /// Go back to previous scene - Use this method in onClick() events
        /// </summary>
        public void GoBack()
        {
            // You can implement logic to track previous scene or use a default
            LoadSceneByName(mainMenuSceneName, defaultLoadSceneMode);
        }

        /// <summary>
        /// Exit application - Use this method in onClick() events
        /// </summary>
        public void ExitApplication()
        {
            #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
            #else
                Application.Quit();
            #endif
        }

        /// <summary>
        /// Add a new scene button configuration at runtime
        /// </summary>
        /// <param name="button">Button component</param>
        /// <param name="sceneName">Scene to load</param>
        /// <param name="buttonLabel">Label for the button</param>
        public void AddSceneButton(Button button, string sceneName, string buttonLabel = "Go to Scene")
        {
            var newSceneButton = new SceneButton
            {
                navigationButton = button,
                sceneName = sceneName,
                buttonLabel = buttonLabel,
                loadMode = defaultLoadSceneMode
            };

            sceneButtons.Add(newSceneButton);
            
            // Initialize this specific button
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => LoadSpecificScene(newSceneButton));
                
                var buttonText = button.GetComponentInChildren<Text>();
                if (buttonText != null)
                {
                    buttonText.text = buttonLabel;
                }
            }
        }

        /// <summary>
        /// Remove all onClick listeners from buttons
        /// </summary>
        public void ClearButtonListeners()
        {
            foreach (var sceneButton in sceneButtons)
            {
                if (sceneButton.navigationButton != null)
                {
                    sceneButton.navigationButton.onClick.RemoveAllListeners();
                }
            }
        }

        private void OnDestroy()
        {
            // Clean up listeners when object is destroyed
            ClearButtonListeners();
        }
    }
}
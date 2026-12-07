using System;
using UnityEngine;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Launches Google Play's native In-App Review sheet using <c>com.google.android.play:review:2.0.x</c>.
    /// Falls back to <paramref name="onUnavailable"/> only when the library is absent or Play Services cannot start the flow.
    /// </summary>
    internal static class AndroidInAppReview
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        sealed class CompleteListener : AndroidJavaProxy
        {
            readonly Action<AndroidJavaObject> callback;

            public CompleteListener(Action<AndroidJavaObject> callback)
                : base("com.google.android.gms.tasks.OnCompleteListener")
            {
                this.callback = callback;
            }

            // Called by Java: OnCompleteListener.onComplete(Task task)
            public void onComplete(AndroidJavaObject task)
            {
                callback?.Invoke(task);
            }
        }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
        // Play's task listeners run on an Android thread, not Unity's main thread: hand the fallback back to
        // Unity before it touches Unity APIs (Application.OpenURL).
        sealed class MainThread : MonoBehaviour
        {
            static MainThread instance;
            static readonly System.Collections.Generic.Queue<Action> queue = new System.Collections.Generic.Queue<Action>();

            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject("MMKit_InAppReview") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<MainThread>();
            }

            public static void Post(Action action)
            {
                if (action == null) return;
                lock (queue) queue.Enqueue(action);
            }

            void Update()
            {
                while (true)
                {
                    Action next;
                    lock (queue)
                    {
                        if (queue.Count == 0) return;
                        next = queue.Dequeue();
                    }
                    next();
                }
            }
        }
#endif

        public static void Request(Action onUnavailable)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            MainThread.Ensure();
            var fallback = onUnavailable;
            onUnavailable = () => MainThread.Post(fallback);
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null)
                {
                    onUnavailable?.Invoke();
                    return;
                }

                using var factory = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory");
                var manager = factory.CallStatic<AndroidJavaObject>("create", activity);
                var requestTask = manager.Call<AndroidJavaObject>("requestReviewFlow");

                requestTask.Call<AndroidJavaObject>("addOnCompleteListener", new CompleteListener(task =>
                {
                    try
                    {
                        if (task != null && task.Call<bool>("isSuccessful"))
                        {
                            var reviewInfo = task.Call<AndroidJavaObject>("getResult");
                            manager.Call<AndroidJavaObject>("launchReviewFlow", activity, reviewInfo);
                        }
                        else
                        {
                            Debug.LogWarning("[MMKit] Google Play In-App Review requestReviewFlow unsuccessful; falling back to store page.");
                            onUnavailable?.Invoke();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[MMKit] Google Play launchReviewFlow failed: {ex.Message}");
                        onUnavailable?.Invoke();
                    }
                }));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MMKit] Google Play In-App Review unavailable ({e.Message}); opening Play Store page.");
                onUnavailable?.Invoke();
            }
#else
            onUnavailable?.Invoke();
#endif
        }
    }
}

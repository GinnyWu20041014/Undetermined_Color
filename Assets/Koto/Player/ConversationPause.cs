using System.Collections.Generic;
using UnityEngine;

/// <summary>Pause gameplay while a conversation is visible.</summary>
[DefaultExecutionOrder(-32000)]
public sealed class ConversationPause : MonoBehaviour
{
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    public static bool IsPaused { get; private set; }
    private bool paused;
    private float previousScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        var host = new GameObject("Conversation Pause");
        DontDestroyOnLoad(host);
        host.AddComponent<ConversationPause>();
    }

    private void Update()
    {
        bool visible = false;
        foreach (ConversationController conversation in FindObjectsOfType<ConversationController>())
        {
            Canvas canvas = conversation.GetComponent<Canvas>();
            if (conversation.isActiveAndEnabled && canvas != null && canvas.isActiveAndEnabled)
            {
                visible = true;
                break;
            }
        }

        if (visible && !paused) Pause();
        else if (!visible && paused) Resume();
    }

    private void Pause()
    {
        paused = true;
        IsPaused = true;
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        SuspendTaggedActors("Player");
        SuspendTaggedActors("Enemy");
    }

    private void SuspendTaggedActors(string tag)
    {
        foreach (GameObject actor in GameObject.FindGameObjectsWithTag(tag))
        {
            foreach (Behaviour behaviour in actor.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour == null || !behaviour.enabled ||
                    !(behaviour is MonoBehaviour || behaviour is Animator ||
                      behaviour is UnityEngine.AI.NavMeshAgent) ||
                    behaviour is ConversationController || behaviour is ConversationTypewriter ||
                    behaviour is TutorialTextTrigger || behaviour == this)
                    continue;
                suspended.Add(behaviour);
                behaviour.enabled = false;
            }
        }
    }

    private void Resume()
    {
        paused = false;
        IsPaused = false;
        Time.timeScale = previousScale;
        foreach (Behaviour behaviour in suspended)
            if (behaviour != null) behaviour.enabled = true;
        suspended.Clear();
    }

    private void OnDestroy()
    {
        if (paused) Resume();
    }
}


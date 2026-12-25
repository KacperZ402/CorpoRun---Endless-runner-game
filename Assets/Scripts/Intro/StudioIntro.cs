using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

// Intro studia na starcie gry, zaraz po ekranie "Made with Unity".
// Scena Intro musi być pierwsza na liście scen (File → Build Profiles → Scene List), a scena gry zaraz pod nią.
// Gra wczytuje się w tle, gdy leci film. Restart i Main Menu wczytują samą scenę gry, więc intro się nie powtarza.
[RequireComponent(typeof(VideoPlayer))]
public class StudioIntro : MonoBehaviour
{
    // Gdy film przez tyle sekund stoi w miejscu albo wcale nie rusza, gra zaczyna się bez niego
    private const float MaxStall = 4f;

    [Tooltip("Dotknięcie ekranu pomija intro")]
    [SerializeField] private bool tapToSkip = true;

    private VideoPlayer video;
    private AsyncOperation loading;
    private bool finished;

    private void Awake()
    {
        video = GetComponent<VideoPlayer>();
        video.loopPointReached += OnVideoEnded;
        video.errorReceived += OnVideoError;
    }

    private IEnumerator Start()
    {
        // Pierwsza scena rusza jeszcze pod ekranem "Made with Unity", więc film ma czas się przygotować
        video.Prepare();
        while (!SplashScreen.isFinished)
            yield return null;

        video.Play();

        long lastFrame = -1;
        float stall = 0f;

        while (!finished)
        {
            yield return null;

            if (video.frame != lastFrame)
            {
                lastFrame = video.frame;
                stall = 0f;

                // Dopiero gdy film już leci, żeby wczytywanie nie opóźniało jego startu.
                // Low – żeby go też nie przycinało
                if (loading == null)
                    LoadGame(ThreadPriority.Low);
            }
            else
            {
                // Min, bo pierwsza klatka po powrocie do gry z tła bywa bardzo długa
                stall += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            }

            if (stall > MaxStall)
            {
                Debug.LogWarning("[Intro] Film stoi w miejscu, gra rusza bez niego");
                finished = true;
            }

            if (tapToSkip && Input.GetMouseButtonDown(0))
                finished = true;
        }

        // Koniec filmu – to, co zostało, ma się wczytać jak najszybciej
        LoadGame(ThreadPriority.High);
        loading.allowSceneActivation = true;
    }

    // Wczytuje w tle następną scenę z listy, czyli scenę gry. Kolejne wywołanie zmienia tylko priorytet
    private void LoadGame(ThreadPriority priority)
    {
        if (loading == null)
        {
            // Priorytet jest wspólny dla całej gry, więc po wejściu do niej wraca do poprzedniego
            ThreadPriority previous = Application.backgroundLoadingPriority;

            loading = SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().buildIndex + 1);
            loading.allowSceneActivation = false;
            loading.completed += _ => Application.backgroundLoadingPriority = previous;
        }

        Application.backgroundLoadingPriority = priority;
    }

    private void OnVideoEnded(VideoPlayer source)
    {
        finished = true;
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogWarning($"[Intro] Film się nie odtworzył: {message}");
        finished = true;
    }
}

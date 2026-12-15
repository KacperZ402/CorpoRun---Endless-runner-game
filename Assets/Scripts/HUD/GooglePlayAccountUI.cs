using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Konto Google Play w menu: przycisk logowania (widoczny tylko, gdy gracz nie jest zalogowany)
// i napis ze stanem (kto zalogowany, czy postęp jest już w chmurze). Oba pola są opcjonalne.
// Wrzuć na panel w menu (np. Opcje), NIE na sam przycisk – przycisk jest chowany po zalogowaniu.
public class GooglePlayAccountUI : MonoBehaviour
{
    [SerializeField] private Button signInButton;
    [SerializeField] private TMP_Text statusText;

    [Header("Teksty")]
    [SerializeField] private string notSignedInText = "Not signed in";
    [SerializeField] private string signingInText = "Signing in...";
    [Tooltip("{0} = nazwa gracza w Google Play")]
    [SerializeField] private string signedInFormat = "Signed in as {0}";
    [SerializeField] private string syncingText = "Saving to the cloud...";
    [SerializeField] private string syncedText = "Progress saved in the cloud";
    [SerializeField] private string failedText = "Cloud save failed, will retry";

    private void Awake()
    {
        if (signInButton != null)
            signInButton.onClick.AddListener(SignIn);
    }

    private void OnEnable()
    {
        GooglePlayManager.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GooglePlayManager.Changed -= Refresh;
    }

    private void SignIn()
    {
        if (GooglePlayManager.Instance != null)
            GooglePlayManager.Instance.SignIn();
    }

    private void Refresh()
    {
        GooglePlayManager google = GooglePlayManager.Instance;
        bool signedIn = google != null && google.IsSignedIn;
        bool signingIn = google != null && google.IsSigningIn;

        if (signInButton != null)
            signInButton.gameObject.SetActive(google != null && !signedIn && !signingIn);

        if (statusText == null) return;

        if (signingIn)
        {
            statusText.text = signingInText;
        }
        else if (!signedIn)
        {
            statusText.text = notSignedInText;
        }
        else
        {
            string cloud = google.Cloud switch
            {
                GooglePlayManager.CloudState.Syncing => syncingText,
                GooglePlayManager.CloudState.Synced => syncedText,
                GooglePlayManager.CloudState.Failed => failedText,
                _ => ""
            };

            string account = string.Format(signedInFormat, google.PlayerName);
            statusText.text = cloud.Length > 0 ? account + "\n" + cloud : account;
        }
    }
}

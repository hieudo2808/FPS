using TMPro;

namespace FPS
{
    /// <summary>Sets the page in printed, hand-written or terminal type, and signs it with the operator's name.</summary>
    public sealed class CampaignReaderLettering
    {
        private readonly CampaignHUD hud;

        public CampaignReaderLettering(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private DocumentLettering readerLettering;

        internal DocumentLettering ChoiceLettering => hud.Reader.readerSkin == ReaderSkin.Terminal
            ? DocumentLettering.Terminal : DocumentLettering.Printed;

        /// <summary>Printed, hand-written or terminal lettering for the page; the status line and key hints stay HUD text.</summary>
        internal void ApplyLettering(CampaignFileId file)
        {
            readerLettering = hud.Reader.readerSkin == ReaderSkin.Terminal ? DocumentLettering.Terminal : PaperLettering(file);
            var label = hud.Reader.readerSkin == ReaderSkin.Terminal ? DocumentLettering.Terminal : DocumentLettering.Printed;
            ApplyDocumentFont(hud.readerKicker, label, Theme.Small);
            bool typed = readerLettering == DocumentLettering.Printed;
            // Typewriter capitals are wide: a smaller title keeps references such as "(AL-04)" on one line.
            ApplyDocumentFont(hud.readerTitle, readerLettering, typed ? Theme.Title * .82f : Theme.Title, bold: typed);
            ApplyDocumentFont(hud.readerBody, readerLettering, Theme.Body);
            ApplyDocumentFont(hud.readerSignLabel, label, Theme.Small);
            hud.readerBody.lineSpacing = readerLettering == DocumentLettering.Handwritten ? 0 : 12;
            hud.readerKicker.characterSpacing = hud.readerSignLabel.characterSpacing = 2;
            ApplyDocumentFont(hud.readerSignature, DocumentLettering.Handwritten, Theme.Title);
            hud.readerSignature.text = SignatureName();
            hud.readerSignature.maxVisibleCharacters = 0;
        }

        internal void ApplyDocumentFont(TMP_Text text, DocumentLettering lettering, float themeSize, bool bold = false)
        {
            if (text == null) return;
            TMP_FontAsset font = lettering switch
            {
                DocumentLettering.Handwritten => hud.handwrittenFont,
                DocumentLettering.Terminal => hud.terminalFont,
                _ => bold ? hud.printedBoldFont : hud.printedFont
            };
            if (font == null) font = Theme.BodyFont;
            float scale = lettering == DocumentLettering.Handwritten ? 1.3f : lettering == DocumentLettering.Terminal ? .92f : .95f;
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.fontSize = themeSize * scale;
            text.fontStyle = FontStyles.Normal;
        }

        private static DocumentLettering PaperLettering(CampaignFileId file) => file switch
        {
            CampaignFileId.OptionalFactory01 or CampaignFileId.OptionalFactory02
                or CampaignFileId.OptionalAsylum02 or CampaignFileId.OptionalAsylum03
                or CampaignFileId.OptionalLab03 => DocumentLettering.Handwritten,
            _ => DocumentLettering.Printed
        };

        private string SignatureName()
        {
            var campaign = Campaign;
            ulong local = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;
            if (campaign != null)
                for (int i = 0; i < campaign.InsertionPartySize; i++)
                {
                    var entry = campaign.InsertionParticipant(i);
                    if (entry.clientId != local) continue;
                    string code = CampaignCodename.For(entry.character);
                    return code.Length > 1 ? code.Substring(0, 1) + code.Substring(1).ToLowerInvariant() : code;
                }
            return "Operator";
        }
    }

    /// <summary>The type a page is set in.</summary>
    public enum DocumentLettering : byte { Printed, Handwritten, Terminal }
}

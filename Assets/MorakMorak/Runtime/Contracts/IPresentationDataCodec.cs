namespace MorakMorak.Contracts
{
    public interface IPresentationDataCodec
    {
        FeatureValidationResult<object> Parse(PresentationDocumentKind kind, string text);
        FeatureValidationResult<object> Decode(PresentationDocumentKind kind, byte[] bytes);
        FeatureValidationResult<string> EncodeTheme(ThemeDefinitionSnapshot theme, bool readable = false);
        FeatureValidationResult<string> EncodeSelection(ThemeSelectionSnapshot selection);
        string Hash(byte[] bytes);
    }
}

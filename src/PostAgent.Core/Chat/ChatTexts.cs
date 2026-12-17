namespace PostAgent.Chat;

// What the reader sees from the chat itself, apart from the model's answers.
public static class ChatTexts
{
    public const string Cleared = "🧹 Контекст розмови очищено. Дайджест лишається, питайте далі.";

    public const string Failed = "Не вдалося відповісти. Спробуйте ще раз.";

    public const string ImageTooLarge = "Зображення завелике: надішліть до 5 МБ.";

    public const string ImageUnsupported = "Цей формат зображення не підтримується: надішліть фото або файл JPEG, PNG чи WebP.";
}

namespace YMH219Chatbot.Models;

/// <summary>Sohbetteki tek bir mesaj. Oluşturulduktan sonra değiştirilemez.</summary>
/// <param name="Rol">Mesajı yazan taraf.</param>
/// <param name="Metin">Mesajın içeriği.</param>
/// <param name="Zaman">Mesajın oluşturulduğu an.</param>
public sealed record Mesaj(Rol Rol, string Metin, DateTime Zaman);

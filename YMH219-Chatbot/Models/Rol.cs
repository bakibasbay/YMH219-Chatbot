namespace YMH219Chatbot.Models;

/// <summary>Bir mesajın sohbetteki hangi taraftan geldiğini belirtir.</summary>
public enum Rol
{
    /// <summary>Uygulamayı kullanan kişi.</summary>
    Kullanici,

    /// <summary>Gemini modeli (asistan).</summary>
    Model
}

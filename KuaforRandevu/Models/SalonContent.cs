namespace KuaforRandevu.Models;

/// <summary>Salonun tanıtım bilgileri. Data/Content/salon.json okunamazsa buradaki değerler görünür.</summary>
public sealed class SalonProfile
{
    public string Name { get; set; } = "Atölye";
    public string Tagline { get; set; } = "Kırklareli'nde saç, sakal ve bakım.";
    public string Headline { get; set; } = "2016'dan beri Yayla'da";
    public string Story { get; set; } = "";
    public string Address { get; set; } = "Yayla Mahallesi, Kırklareli";
    public string Phone { get; set; } = "0288 214 45 90";
    public string Instagram { get; set; } = "@atolye.kirklareli";
    public string Hours { get; set; } = "Her gün 09:00 – 19:00";
    public List<SalonFaq> Faqs { get; set; } = [];

    public string PhoneLink => "tel:" + new string(Phone.Where(char.IsDigit).ToArray());
    public string InstagramLink => "https://instagram.com/" + Instagram.Trim().TrimStart('@');
}

public sealed class SalonFaq
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
}

public sealed class Testimonial
{
    public string Name { get; set; } = "";
    public string Service { get; set; } = "";
    public string Text { get; set; } = "";
    public int Rating { get; set; }
}

/// <summary>Salonun bir bölümü ve oradan kareler.</summary>
public sealed class GalleryRoom
{
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";

    /// <summary>Bölümün altındaki bağlantının açacağı hizmet türü.</summary>
    public string Category { get; set; } = "";

    public List<GalleryShot> Shots { get; set; } = [];
}

public sealed class GalleryShot
{
    public string Image { get; set; } = "";
    public string Alt { get; set; } = "";
    public string Caption { get; set; } = "";

    /// <summary>Dik fotoğraf; sırada yatayların yarısı kadar yer kaplar.</summary>
    public bool Tall { get; set; }
}

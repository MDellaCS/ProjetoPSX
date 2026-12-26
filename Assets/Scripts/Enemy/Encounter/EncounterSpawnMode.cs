/// <summary>Como uma onda avanca e repoe seus inimigos.</summary>
public enum EncounterSpawnMode
{
    /// <summary>Aguarda a derrota das ondas anteriores antes de comecar.</summary>
    Sequential,
    /// <summary>Comeca apos o atraso, mesmo com inimigos vivos das ondas anteriores.</summary>
    Overlap,
    /// <summary>Mantem um teto de inimigos vivos e repoe os mortos ate esgotar a lista.</summary>
    Sustain
}

using UnityEngine;

/// <summary>Exibe um campo quando ao menos uma das condicoes do Inspector for verdadeira.</summary>
public sealed class ShowIfAttribute : PropertyAttribute
{
    public readonly string[] Conditions;

    public ShowIfAttribute(params string[] conditions)
    {
        Conditions = conditions;
    }
}

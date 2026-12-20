using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

[ScriptedImporter(1, "datoratlas")]
internal sealed class GameAtlasImporter : ScriptedImporter
{
    [Serializable]
    private sealed class Layout
    {
        [SerializeField] private Entry[] sprites;
        internal Entry[] Sprites => sprites;
    }

    [Serializable]
    private sealed class Entry
    {
        [SerializeField] private string name;
        [SerializeField] private Rect region;
        [SerializeField] private Vector2 pivot;
        [SerializeField] private Vector4 border;
        [SerializeField] private float pixelsPerUnit;

        internal Sprite CreateSprite(Texture2D texture)
        {
            // размер карт и рамок не зависит от того что они лежат в одном атласе
            var sprite = Sprite.Create(texture, region, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.name = name;
            return sprite;
        }
    }

    public override void OnImportAsset(AssetImportContext context)
    {
        string texturePath = Path.ChangeExtension(context.assetPath, ".png");
        context.DependsOnArtifact(texturePath);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(context.assetPath));

        foreach (Entry entry in layout.Sprites)
        {
            Sprite sprite = entry.CreateSprite(texture);
            context.AddObjectToAsset(sprite.name, sprite);
            if (sprite.name == "WhitePixel")
                context.SetMainObject(sprite);
        }
    }
}

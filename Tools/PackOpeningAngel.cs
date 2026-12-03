// Run with Unity CLI script eval from this project. The generated source is a 5x2 grid.
var sourcePath = "ArtSources/OpeningAngel/AngelWingbeat-grid.png";
var outputPath = "Assets/StreamingAssets/Media/Reimagined/Title/AngelOpeningFrames.png";
var source = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
UnityEngine.Texture2D strip = null;
try
{
    if (!UnityEngine.ImageConversion.LoadImage(source, System.IO.File.ReadAllBytes(sourcePath)))
        throw new System.Exception("Could not decode generated angel sheet");
    int cellWidth = (source.width + 4) / 5;
    int cellHeight = source.height / 2;
    strip = new UnityEngine.Texture2D(cellWidth * 10, cellHeight, UnityEngine.TextureFormat.RGBA32, false);
    strip.SetPixels32(new UnityEngine.Color32[strip.width * strip.height]);
    var report = new System.Text.StringBuilder();
    for (int frame = 0; frame < 10; frame++)
    {
        int column = frame % 5;
        int x0 = column * source.width / 5;
        int x1 = (column + 1) * source.width / 5;
        int y0 = frame < 5 ? source.height - cellHeight : 0;
        var pixels = source.GetPixels(x0, y0, x1 - x0, cellHeight);
        int visible = 0, transparent = 0;
        foreach (var pixel in pixels)
        {
            if (pixel.a > 0.5f) visible++;
            if (pixel.a <= 0.03f) transparent++;
        }
        if (visible < 1000 || transparent < pixels.Length / 5)
            throw new System.Exception("Missing character or transparency in frame " + frame);
        strip.SetPixels(frame * cellWidth, 0, x1 - x0, cellHeight, pixels);
        report.AppendLine($"Frame {frame}: {visible} opaque pixels, {transparent} transparent pixels");
    }
    strip.Apply(false);
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outputPath));
    System.IO.File.WriteAllBytes(outputPath, UnityEngine.ImageConversion.EncodeToPNG(strip));
    UnityEditor.AssetDatabase.Refresh();
    AzureDreamsReimagined.Editor.ReimaginedMediaManifest.Rebuild();
    if (!AzureDreamsReimagined.AssetMode.HasMediaOverlay("Title/AngelOpeningFrames.png"))
        throw new System.Exception("Angel overlay missing from runtime manifest");
    return $"Packed ten transparent frames: {strip.width}x{strip.height}\n" + report;
}
finally
{
    UnityEngine.Object.DestroyImmediate(source);
    if (strip) UnityEngine.Object.DestroyImmediate(strip);
}

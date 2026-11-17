using NUnit.Framework;
using UnityEngine;

public class PregameShapeTests
{
    [Test]
    public void AddingShapeAttachesCanvasRendererBeforeRendering()
    {
        var button = new GameObject("PLAY ONLINE", typeof(RectTransform));
        try
        {
            var shapeType = typeof(PregameMenu).Assembly.GetType("PregameShape", throwOnError: true);
            button.AddComponent(shapeType);

            Assert.That(button.GetComponent<CanvasRenderer>(), Is.Not.Null);
        }
        finally
        {
            Object.DestroyImmediate(button);
        }
    }
}

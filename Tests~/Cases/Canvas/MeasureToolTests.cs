using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using DCFApixels.WhimTex;
using UnityEngine;
using UnityEngine.UIElements;
using WhimTex.Tests;
using WhimTex.Tests.UnityA;

public static class MeasureToolTests
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object Read(object value, string name) => value.GetType().GetField(name, Instance).GetValue(value);
    static void Write(object value, string name, object next) => value.GetType().GetField(name, Instance).SetValue(value, next);
    static object Call(object value, string name, params object[] args) => Array.Find(value.GetType().GetMethods(Instance),
        method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(value, args);

    public static string Run() => TestContext.Run("Measure creates, edits and turns canvas-pixel distances into usable guides", test =>
        UnityAScope.RunOwned(scope =>
        {
            var window = scope.OwnWindow(ScriptableObject.CreateInstance<WhimTexWindow>());
            var document = (WhimTexDocument)Read(window, "activeDocument");
            document.width = 320;
            document.height = 180;
            var drawing = new DrawingLayerBehaviour();
            document.layers.Add(drawing);
            window.CreateGUI();

            var canvas = (VisualElement)Read(window, "toolkitCanvas");
            typeof(VisualElement).GetProperty("layout", Instance).SetValue(canvas, new Rect(0, 0, 1000, 720));
            Call(canvas, "SetDocument", null, document.width, document.height, null, false, null, null);
            var imageProperty = canvas.GetType().GetProperty("ImageRect", Instance);
            Rect Image() => (Rect)imageProperty.GetValue(canvas);
            var viewport = Read(window, "canvasViewport");
            var size = new Vector2(document.width, document.height);
            Vector2 View(Vector2 pixels)
            {
                var image = Image();
                return (Vector2)Call(canvas, "ToView", new Vector2(image.x + pixels.x / size.x * image.width,
                    image.yMax - pixels.y / size.y * image.height));
            }
            void Tool(string name) => Call(window, "SetCanvasTool", Enum.Parse(Read(window, "canvasTool").GetType(), name));
            Tool("Measure");
            var manipulator = Read(window, "measureManipulator");
            var root = window.rootVisualElement;
            test.True(root.Q<Button>("measureTool") != null, "Measure is available in the canvas toolbar");
            var createGuide = root.Q<Button>("measureCreateGuide");
            test.True(createGuide != null && !createGuide.enabledSelf, "A guide requires a measurable segment");
            var guides = (IList)Read(window, "canvasGuides");
            void AssertPoint(Vector2 expected, Vector2 actual, string label)
            {
                test.Near(expected.x, actual.x, .002, label + " X");
                test.Near(expected.y, actual.y, .002, label + " Y");
            }
            (Vector2 a, Vector2 b) Segment()
            {
                object[] points = { Vector2.zero, Vector2.zero };
                test.True((bool)Call(window, "TryGetMeasurement", points), "A completed segment is available");
                return ((Vector2)points[0], (Vector2)points[1]);
            }
            void Begin(Vector2 start, bool constrain, bool disableSnap) => test.True(
                (bool)Call(manipulator, "Begin", View(start), PointerId.mousePointerId, constrain, disableSnap),
                "The measure manipulator accepts the pointer");
            void Update(Vector2 point, bool constrain = false, bool disableSnap = false) =>
                Call(manipulator, "Update", View(point), constrain, disableSnap);
            void Drag(Vector2 start, Vector2 finish, bool constrain = false, bool disableSnap = false)
            {
                Begin(start, constrain, disableSnap);
                Update(finish, constrain, disableSnap);
                Call(manipulator, "End", false);
            }
            void Escape()
            {
                test.True((bool)Call(window, "HandleMeasureEscape"), "Escape is consumed by Measure");
            }

            var a = new Vector2(60, 130);
            var b = new Vector2(140, 70);
            Drag(a, b);
            var points = Segment();
            AssertPoint(a, points.a, "Start of the first measurement");
            AssertPoint(b, points.b, "End of the first measurement");
            test.True(createGuide.enabledSelf, "A completed segment can become a guide");
            string values = root.Q<Label>("measureReadout").text;
            var numbers = Regex.Matches(values, @"[-−+]?[0-9]+(?:[.,][0-9]+)?");
            test.Equal(4, numbers.Count, "The header shows length, signed X and Y deltas, and angle");
            double Number(int index) => double.Parse(numbers[index].Value.Replace('−', '-').Replace(',', '.'), CultureInfo.InvariantCulture);
            test.Near(100, Number(0), .01, "Length in document pixels");
            test.Near(80, Number(1), .01, "Horizontal delta");
            test.Near(60, Number(2), .01, "Vertical delta uses increasing Y down");
            test.Near(36.87, Number(3), .06, "Angle in degrees clockwise from right");

            Call(viewport, "ZoomAt", canvas.contentRect, size, Image(), canvas.contentRect.center, 1.55f);
            Call(viewport, "Pan", canvas.contentRect, size, Image(), new Vector2(23, -17));
            Call(canvas, "SetViewRotation", 37f, false);
            points = Segment();
            AssertPoint(a, points.a, "Zoom, pan and rotation preserve start");
            AssertPoint(b, points.b, "Zoom, pan and rotation preserve end");
            test.Equal(values, root.Q<Label>("measureReadout").text, "View navigation preserves all values");

            var b2 = new Vector2(170, 65);
            Drag(b, b2);
            points = Segment();
            AssertPoint(a, points.a, "Dragging the end preserves the start");
            AssertPoint(b2, points.b, "End handle maps through the rotated view");
            var a2 = new Vector2(50, 142);
            Drag(a, a2);
            points = Segment();
            AssertPoint(a2, points.a, "Start handle maps through the rotated view");
            AssertPoint(b2, points.b, "Dragging the start preserves the end");
            var delta = new Vector2(23, 18);
            Vector2 midpoint = (a2 + b2) * .5f;
            Drag(midpoint, midpoint + delta, disableSnap: true);
            points = Segment();
            AssertPoint(a2 + delta, points.a, "Dragging the segment translates start");
            AssertPoint(b2 + delta, points.b, "Dragging the segment translates end");
            Begin(points.b, false, true);
            Update(new Vector2(270, 37), disableSnap: true);
            Escape();
            var restored = Segment();
            AssertPoint(points.a, restored.a, "Escape restores the original start during a drag");
            AssertPoint(points.b, restored.b, "Escape restores the original end during a drag");
            Escape();
            object[] empty = { Vector2.zero, Vector2.zero };
            test.True(!(bool)Call(window, "TryGetMeasurement", empty), "Escape clears an idle measurement");

            var outside = new Vector2(-24, 46);
            Drag(outside, new Vector2(66, 100), constrain: true);
            points = Segment();
            AssertPoint(outside, points.a, "Measure works outside the canvas");
            var constrained = points.b - points.a;
            test.True(constrained.x > 0 && constrained.y > 0, "Shift keeps the quadrant");
            test.Near(constrained.x, constrained.y, .002, "Shift quantizes the angle in document coordinates");

            var guideStart = points.a;
            var guideEnd = points.b;
            test.True(!(bool)Call(window, "AddCanvasGuideFromMeasurement", guideStart, guideStart), "A degenerate line cannot create a guide");
            Call(createGuide.clickable, "Invoke", new object[] { null });
            test.Equal(1, guides.Count, "A measurement creates one standard guide");
            var guide = guides[0];
            Vector2 guideNormal = (Vector2)Read(guide, "normal");
            float guidePosition = (float)Read(guide, "position");
            Vector2 GuideSpace(Vector2 point) => new Vector2(point.x, size.y - point.y);
            test.Near(1, guideNormal.magnitude, .0001, "Guide has a unit normal");
            test.Near(guidePosition, Vector2.Dot(GuideSpace(guideStart), guideNormal), .002, "Guide passes through the measured start");
            test.Near(guidePosition, Vector2.Dot(GuideSpace(guideEnd), guideNormal), .002, "Guide passes through the measured end");
            Call(window, "RestoreCanvasGuides", false);
            test.Equal(0, guides.Count, "One guide Undo removes the line");
            Call(window, "RestoreCanvasGuides", true);
            test.Equal(1, guides.Count, "Guide Redo restores the line");

            Escape();
            Write(window, "canvasGuidesSnap", true);
            float tolerance = (float)window.GetType().GetProperty("GuideSnapTolerance", Instance).GetValue(window);
            Vector2 expected = (guideStart + guideEnd) * .5f;
            Vector2 near = expected + new Vector2(guideNormal.x, -guideNormal.y) * (tolerance * .5f);
            var far = new Vector2(270, 40);
            Drag(far, near);
            AssertPoint(expected, Segment().b, "Measure endpoint snaps to the generated guide");
            Escape();
            Drag(far, near, disableSnap: true);
            AssertPoint(near, Segment().b, "Ctrl bypass preserves the free Measure endpoint");
            Tool("Brush");
            Vector2 paint = (Vector2)Call(window, "GetCanvasPaintPosition", View(near), false, false, false);
            AssertPoint(View(expected), paint, "Brush can follow the generated guide");
            Call(window, "CapturePaintingGuide", View(near), false);
            Write(window, "paintingLayer", drawing);
            try
            {
                var away = expected + (near - expected) * 8f;
                Vector2 locked = (Vector2)Call(window, "GetCanvasPaintPosition", View(away), true, false, false);
                AssertPoint(View(expected), locked, "Shift locks Brush to the created guide away from its snap radius");
            }
            finally { Write(window, "paintingLayer", null); }
            test.True(!(bool)Call(window, "HasDocumentChanges"), "Measurements and guides do not mark the image document as edited");
        }));
}

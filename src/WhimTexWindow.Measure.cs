using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexWindow
    {
        [NonSerialized] private Vector2 measurementStart, measurementEnd;
        private CanvasMeasureManipulator measureManipulator;
        private VisualElement measureOverlay;
        private Label measureLengthLabel, measureAngleLabel, measureReadout;
        private Button measureCreateGuide;
        private const float MeasureLabelPadding = 4f;

        private bool CanMeasureCanvas => canvasTool == CanvasTool.Measure && activeDocument != null &&
            toolkitCanvas != null && toolkitCanvas.ImageRect.width > 0f && toolkitCanvas.ImageRect.height > 0f;

        private bool TryGetMeasurement(out Vector2 start, out Vector2 end)
        {
            start = measurementStart;
            end = measurementEnd;
            return (end - start).sqrMagnitude > 1e-8f;
        }

        private void BuildCanvasMeasureTool()
        {
            measureManipulator?.End(cancel: true);
            measureManipulator = new CanvasMeasureManipulator(this);
            measureOverlay = toolkitCanvas.Overlays.Create(DrawCanvasMeasurement, RefreshCanvasMeasurementLabels);
            measureOverlay.name = "measureOverlay";
            measureLengthLabel = CreateMeasureLabel("measureLength");
            measureAngleLabel = CreateMeasureLabel("measureAngle");
            measureOverlay.Add(measureLengthLabel);
            measureOverlay.Add(measureAngleLabel);
            toolkitCanvas.AddManipulator(measureManipulator);
        }

        private static Label CreateMeasureLabel(string name)
        {
            var label = new Label { name = name, pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.display = DisplayStyle.None;
            label.style.color = Color.white;
            label.style.backgroundColor = new Color(.08f, .08f, .08f, .85f);
            label.style.paddingLeft = label.style.paddingRight = MeasureLabelPadding;
            label.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f), 0f);
            return label;
        }

        private void AddCanvasMeasureSettings()
        {
            VisualElement row = CreateCanvasSettingsRow();
            BindCanvasSettingsRow(row, CanvasTool.Measure);
            measureReadout = new Label { name = "measureReadout" };
            measureCreateGuide = WhimTexUI.CreateToolbarButton("Create Guide from Measurement", () =>
            {
                if (canvasTool != CanvasTool.Measure || measureManipulator?.IsDragging == true ||
                    !TryGetMeasurement(out Vector2 start, out Vector2 end)) return;
                if (AddCanvasGuideFromMeasurement(start, end)) toolkitCanvas.Focus();
            });
            measureCreateGuide.name = "measureCreateGuide";
            row.Add(measureReadout);
            row.Add(measureCreateGuide);
            toolkitHeaderBindings.Add(RefreshCanvasMeasurementReadout);
            toolkitCanvasViewHeader.Add(row);
        }

        private void RefreshCanvasMeasureTool()
        {
            if (canvasTool != CanvasTool.Measure) measureManipulator?.End(cancel: true);
            RefreshCanvasMeasurement();
        }

        private void ClearCanvasMeasurement()
        {
            measureManipulator?.End(cancel: true);
            measurementStart = measurementEnd = Vector2.zero;
            RefreshCanvasMeasurement();
        }

        private bool HandleMeasureEscape()
        {
            if (canvasTool != CanvasTool.Measure) return false;
            if (measureManipulator?.IsDragging == true)
            {
                measureManipulator.End(cancel: true);
                return true;
            }
            if (!TryGetMeasurement(out _, out _)) return false;
            ClearCanvasMeasurement();
            return true;
        }

        private void RefreshCanvasMeasurement()
        {
            RefreshCanvasMeasurementReadout();
            RefreshCanvasMeasurementLabels();
            measureOverlay?.MarkDirtyRepaint();
        }

        private static string MeasureNumber(float value) => (Mathf.Abs(value) < .005f ? 0f : value).ToString("0.##");

        // Positive angles rotate clockwise in document coordinates (positive Y in the readout is down).
        private static float MeasureAngle(Vector2 delta) =>
            Mathf.Atan2(delta.y == 0f ? 0f : -delta.y, delta.x) * Mathf.Rad2Deg;

        private static string FormatMeasureAngle(Vector2 delta) => MeasureNumber(MeasureAngle(delta)) + "°";

        private void RefreshCanvasMeasurementReadout()
        {
            if (measureReadout == null) return;
            bool measured = TryGetMeasurement(out Vector2 start, out Vector2 end);
            Vector2 delta = end - start;
            // The readout uses image coordinates, with positive Y down and clockwise angles.
            float dy = -delta.y;
            measureReadout.text = measured
                ? $"Length {MeasureNumber(delta.magnitude)} px   ΔX {MeasureNumber(delta.x)}   ΔY {MeasureNumber(dy)}   Angle {FormatMeasureAngle(delta)}"
                : "Length —   ΔX —   ΔY —   Angle —";
            measureCreateGuide.SetEnabled(measured && HasCanvasLayers && measureManipulator?.IsDragging != true);
        }

        private void RefreshCanvasMeasurementLabels()
        {
            if (measureLengthLabel == null) return;
            if (!CanMeasureCanvas || !TryGetMeasurement(out Vector2 start, out Vector2 end))
            {
                measureLengthLabel.style.display = measureAngleLabel.style.display = DisplayStyle.None;
                return;
            }

            CanvasCoordinates coordinates = toolkitCanvas.Coordinates;
            Rect view = toolkitCanvas.contentRect;
            Vector2 a = coordinates.DocumentToView(start), b = coordinates.DocumentToView(end);
            Vector2 middle = (a + b) * .5f;
            Rect lengthBounds = default;
            bool showLength = view.Contains(middle);
            measureLengthLabel.style.display = showLength ? DisplayStyle.Flex : DisplayStyle.None;
            if (showLength)
            {
                measureLengthLabel.text = MeasureNumber((end - start).magnitude) + " px";
                Vector2 size = MeasureLabelSize(measureLengthLabel);
                lengthBounds = new Rect(middle.x - size.x * .5f, middle.y - 7f - size.y, size.x, size.y);
                PlaceMeasureLabel(measureLengthLabel, lengthBounds.center);
            }

            float radius = MeasureArcRadius((b - a).magnitude);
            Rect arcBounds = Rect.MinMaxRect(a.x - radius, a.y - radius, a.x + radius, a.y + radius);
            bool showAngle = view.Contains(a) || view.Overlaps(arcBounds);
            measureAngleLabel.style.display = showAngle ? DisplayStyle.Flex : DisplayStyle.None;
            if (!showAngle) return;
            float angle = MeasureAngle(end - start);
            measureAngleLabel.text = MeasureNumber(angle) + "°";
            Vector2 angleSize = MeasureLabelSize(measureAngleLabel);
            float bisector = angle * (.5f * Mathf.Deg2Rad);
            Vector2 direction = canvasViewport.ToViewDelta(new Vector2(Mathf.Cos(bisector), Mathf.Sin(bisector)));
            PlaceMeasureLabel(measureAngleLabel, PlaceMeasureAngle(a, direction, radius, angleSize, view, lengthBounds));
        }

        private static Vector2 MeasureLabelSize(Label label)
        {
            Vector2 size = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            return size + new Vector2(MeasureLabelPadding * 2f, 0f);
        }

        private static void PlaceMeasureLabel(Label label, Vector2 center)
        {
            label.style.left = center.x;
            label.style.top = center.y;
        }

        private static Vector2 PlaceMeasureAngle(Vector2 origin, Vector2 direction, float radius,
            Vector2 size, Rect view, Rect lengthBounds)
        {
            Vector2 half = size * .5f;
            float inset = Vector2.Dot(new Vector2(Mathf.Abs(direction.x), Mathf.Abs(direction.y)), half);
            Vector2 arcPoint = origin + direction * radius;
            Vector2 preferred = arcPoint + direction * (5f + inset);
            Vector2 min = Vector2.Min(view.min + half, view.center);
            Vector2 max = Vector2.Max(view.max - half, view.center);
            preferred = Vector2.Min(Vector2.Max(preferred, min), max);
            if (lengthBounds.width <= 0f || !lengthBounds.Overlaps(new Rect(preferred - half, size)))
                return preferred;

            const float gap = 3f;
            Vector2 best = preferred;
            float nearest = float.PositiveInfinity;
            Consider(new Vector2(preferred.x, lengthBounds.yMin - half.y - gap));
            Consider(new Vector2(lengthBounds.xMin - half.x - gap, preferred.y));
            Consider(new Vector2(lengthBounds.xMax + half.x + gap, preferred.y));
            Consider(new Vector2(preferred.x, lengthBounds.yMax + half.y + gap));
            return best;

            void Consider(Vector2 candidate)
            {
                if (candidate.x < min.x || candidate.x > max.x || candidate.y < min.y || candidate.y > max.y) return;
                float distance = (candidate - arcPoint).sqrMagnitude;
                if (distance >= nearest) return;
                nearest = distance;
                best = candidate;
            }
        }

        private void DrawCanvasMeasurement(MeshGenerationContext context)
        {
            if (!CanMeasureCanvas || !TryGetMeasurement(out Vector2 start, out Vector2 end)) return;
            CanvasCoordinates coordinates = toolkitCanvas.Coordinates;
            Vector2 a = coordinates.DocumentToView(start), b = coordinates.DocumentToView(end);
            Painter2D painter = context.painter2D;
            DrawMeasurementAngle(painter, a, (b - a).magnitude,
                canvasViewport.ToViewDelta(Vector2.right), MeasureAngle(end - start));
            painter.BeginPath();
            CanvasHandlePainter.Line(painter, a, b);
            CanvasHandlePainter.StrokeOutlined(painter, Color.white, 1f, Color.black);
            CanvasHandlePainter.Disc(painter, a, 4f, Color.black);
            CanvasHandlePainter.Disc(painter, b, 4f, Color.black);
            CanvasHandlePainter.Disc(painter, a, 3f, Color.white);
            CanvasHandlePainter.Disc(painter, b, 3f, Color.white);
        }

        private static void DrawMeasurementAngle(Painter2D painter, Vector2 origin, float length,
            Vector2 horizontal, float angle)
        {
            float radius = MeasureArcRadius(length);
            if (radius <= 4f || Mathf.Abs(angle) < .005f) return;

            float startAngle = Mathf.Atan2(horizontal.y, horizontal.x) * Mathf.Rad2Deg;
            painter.BeginPath();
            CanvasHandlePainter.Line(painter, origin, origin + horizontal * (radius + 6f));
            painter.MoveTo(origin + horizontal * radius);
            painter.Arc(origin, radius, startAngle, startAngle + angle,
                angle > 0f ? ArcDirection.Clockwise : ArcDirection.CounterClockwise);
            CanvasHandlePainter.StrokeOutlined(painter, new Color(.8f, .84f, .89f), 1f, Color.black);
        }

        private static float MeasureArcRadius(float length) => Mathf.Min(20f, length * .65f);

        private sealed class CanvasMeasureManipulator : PointerManipulator
        {
            private enum Grip { Create, Start, End, Line }
            private const float EndpointRadius = 7f;
            private const float SegmentRadius = 4f;
            private readonly WhimTexWindow owner;
            private int pointer = -1;
            private Grip grip;
            private Vector2 previousStart, previousEnd, pointerStart, grabOffset, localStart, localCurrent;
            private bool moved;

            internal CanvasMeasureManipulator(WhimTexWindow owner) { this.owner = owner; }
            internal bool IsDragging => pointer >= 0;

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerCaptureOutEvent>(Lost);
                target.RegisterCallback<PointerCancelEvent>(Interrupted);
                target.RegisterCallback<DetachFromPanelEvent>(Detached);
                target.RegisterCallback<KeyDownEvent>(ModifierDown);
                target.RegisterCallback<KeyUpEvent>(ModifierUp);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                End(cancel: true);
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerCaptureOutEvent>(Lost);
                target.UnregisterCallback<PointerCancelEvent>(Interrupted);
                target.UnregisterCallback<DetachFromPanelEvent>(Detached);
                target.UnregisterCallback<KeyDownEvent>(ModifierDown);
                target.UnregisterCallback<KeyUpEvent>(ModifierUp);
            }

            internal MouseCursor? GetCursor(Vector2 localPosition)
            {
                if (!owner.CanMeasureCanvas || !target.contentRect.Contains(localPosition)) return null;
                return (IsDragging ? grip : Hit(localPosition)) == Grip.Create ? null : MouseCursor.MoveArrow;
            }

            private Grip Hit(Vector2 localPosition)
            {
                if (!owner.TryGetMeasurement(out Vector2 start, out Vector2 end)) return Grip.Create;
                CanvasCoordinates coordinates = owner.toolkitCanvas.Coordinates;
                Vector2 a = coordinates.DocumentToView(start), b = coordinates.DocumentToView(end);
                float toStart = (localPosition - a).sqrMagnitude, toEnd = (localPosition - b).sqrMagnitude;
                if (Mathf.Min(toStart, toEnd) <= EndpointRadius * EndpointRadius)
                    return toStart < toEnd ? Grip.Start : Grip.End;
                Vector2 delta = b - a;
                if (delta.sqrMagnitude <= 0f) return Grip.Create;
                Vector2 closest = a + delta * Mathf.Clamp01(Vector2.Dot(localPosition - a, delta) / delta.sqrMagnitude);
                return (localPosition - closest).sqrMagnitude <= SegmentRadius * SegmentRadius ? Grip.Line : Grip.Create;
            }

            private void Down(PointerDownEvent evt)
            {
                if (evt.button != 0 || evt.altKey || owner.canvasZoomManipulator?.IsDragging == true ||
                    !Begin(evt.localPosition, evt.pointerId, evt.shiftKey, evt.ctrlKey || evt.commandKey)) return;
                owner.UpdateCanvasCursor(evt.localPosition, evt.altKey);
                WhimTexUI.ConsumeEvent(evt);
            }

            internal bool Begin(Vector2 localPoint, int pointerId, bool constrain, bool disableSnap)
            {
                if (!owner.CanMeasureCanvas || IsDragging || !target.contentRect.Contains(localPoint)) return false;
                Vector2 point = owner.toolkitCanvas.Coordinates.ViewToDocument(localPoint);
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y)) return false;
                grip = Hit(localPoint);
                previousStart = owner.measurementStart;
                previousEnd = owner.measurementEnd;
                localStart = localCurrent = localPoint;
                pointerStart = point;
                pointer = pointerId;
                moved = false;
                grabOffset = grip == Grip.Start ? previousStart - point : previousEnd - point;
                if (grip == Grip.Create)
                {
                    owner.measurementStart = disableSnap ? point : owner.SnapCanvasGuidePoint(point);
                    owner.measurementEnd = owner.measurementStart;
                    grabOffset = Vector2.zero;
                }
                owner.Focus();
                target.Focus();
                target.CapturePointer(pointerId);
                owner.RefreshCanvasMeasurement();
                return true;
            }

            private void Move(PointerMoveEvent evt)
            {
                if (evt.pointerId != pointer) return;
                if ((evt.pressedButtons & 1) == 0) End(cancel: true);
                else Update(evt.localPosition, evt.shiftKey, evt.ctrlKey || evt.commandKey);
                owner.UpdateCanvasCursor(evt.localPosition, evt.altKey);
                WhimTexUI.ConsumeEvent(evt);
            }

            private void Up(PointerUpEvent evt)
            {
                if (evt.pointerId != pointer || evt.button != 0) return;
                Update(evt.localPosition, evt.shiftKey, evt.ctrlKey || evt.commandKey);
                End(cancel: false);
                owner.UpdateCanvasCursor(evt.localPosition, evt.altKey);
                WhimTexUI.ConsumeEvent(evt);
            }

            private void Lost(PointerCaptureOutEvent evt) { if (evt.pointerId == pointer) End(cancel: true); }
            private void Interrupted(PointerCancelEvent evt) { if (evt.pointerId == pointer) End(cancel: true); }
            private void Detached(DetachFromPanelEvent evt) => End(cancel: true);
            private void ModifierDown(KeyDownEvent evt) => UpdateForModifier(evt.keyCode, evt.shiftKey, evt.ctrlKey || evt.commandKey);
            private void ModifierUp(KeyUpEvent evt) => UpdateForModifier(evt.keyCode, evt.shiftKey, evt.ctrlKey || evt.commandKey);

            private void UpdateForModifier(KeyCode key, bool constrain, bool disableSnap)
            {
                if (key is KeyCode.LeftShift or KeyCode.RightShift or KeyCode.LeftControl or KeyCode.RightControl or
                    KeyCode.LeftCommand or KeyCode.RightCommand) Update(localCurrent, constrain, disableSnap);
            }

            internal void Update(Vector2 localPoint, bool constrain, bool disableSnap)
            {
                if (!IsDragging) return;
                if (!owner.CanMeasureCanvas) { End(cancel: true); return; }
                localCurrent = localPoint;
                moved |= (localPoint - localStart).sqrMagnitude >= 1f;
                if (!moved) return;
                Vector2 point = owner.toolkitCanvas.Coordinates.ViewToDocument(localPoint);
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y)) return;
                if (grip == Grip.Line)
                {
                    Vector2 delta = point - pointerStart;
                    if (!disableSnap)
                    {
                        Vector2 a = previousStart + delta, b = previousEnd + delta;
                        Vector2 first = owner.SnapCanvasGuidePoint(a) - a;
                        Vector2 second = owner.SnapCanvasGuidePoint(b) - b;
                        delta += second != Vector2.zero && (first == Vector2.zero || second.sqrMagnitude < first.sqrMagnitude) ? second : first;
                    }
                    owner.measurementStart = previousStart + delta;
                    owner.measurementEnd = previousEnd + delta;
                }
                else if (grip == Grip.Start)
                    owner.measurementStart = PlaceEndpoint(owner.measurementEnd, point + grabOffset, constrain, disableSnap);
                else
                    owner.measurementEnd = PlaceEndpoint(owner.measurementStart, point + grabOffset, constrain, disableSnap);
                owner.RefreshCanvasMeasurement();
            }

            private Vector2 PlaceEndpoint(Vector2 anchor, Vector2 point, bool constrain, bool disableSnap)
            {
                if (!constrain) return disableSnap ? point : owner.SnapCanvasGuidePoint(point);
                Vector2 offset = point - anchor;
                float steps = Mathf.Round(Mathf.Atan2(offset.y, offset.x) * (4f / Mathf.PI));
                float angle = steps * (Mathf.PI * .25f);
                // Round the unit components so snapped horizontal and vertical lines are exact.
                Vector2 axis = new Vector2(Mathf.Round(Mathf.Cos(angle)), Mathf.Round(Mathf.Sin(angle))).normalized;
                float distance = Mathf.Max(0f, Vector2.Dot(offset, axis));
                Vector2 endpoint = anchor + axis * distance;
                if (disableSnap || !owner.CanSnapCanvasGuides) return endpoint;
                if (owner.TrySnapCanvasGuideIntersection(endpoint, axis, out Vector2 intersection) &&
                    Vector2.Dot(intersection - anchor, axis) >= 0f) return intersection;

                float tolerance = owner.GuideSnapTolerance;
                foreach (CanvasGuide guide in owner.canvasGuides)
                {
                    owner.GuideDocumentPlane(guide, out Vector2 normal, out float position);
                    float direction = Vector2.Dot(normal, axis);
                    if (Mathf.Abs(direction) <= .0001f) continue;
                    float displacement = (position - Vector2.Dot(normal, endpoint)) / direction;
                    if (Mathf.Abs(displacement) > tolerance || distance + displacement < 0f) continue;
                    tolerance = Mathf.Abs(displacement);
                    point = anchor + axis * (distance + displacement);
                }
                return tolerance < owner.GuideSnapTolerance ? point : endpoint;
            }

            internal void End(bool cancel)
            {
                if (!IsDragging) return;
                int captured = pointer;
                pointer = -1;
                if (cancel || !owner.TryGetMeasurement(out _, out _))
                {
                    owner.measurementStart = previousStart;
                    owner.measurementEnd = previousEnd;
                }
                if (target.HasPointerCapture(captured)) target.ReleasePointer(captured);
                owner.RefreshCanvasMeasurement();
            }
        }
    }
}

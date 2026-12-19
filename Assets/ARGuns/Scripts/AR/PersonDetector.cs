using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARGuns
{
    /// <summary>
    /// Riconosce le persone nell'immagine della fotocamera con YOLOX-Nano (Apache 2.0) e dice se
    /// il mirino è sopra una persona, distinguendo testa e corpo.
    /// Gira sulla CPU, spezzato su più frame, circa 5-10 analisi al secondo.
    /// Il mirino è al centro dello schermo, che coincide con il centro dell'immagine della fotocamera,
    /// quindi non serve convertire coordinate tra schermo e immagine.
    /// </summary>
    public class PersonDetector : MonoBehaviour, IBodyDetector
    {
        public struct Box { public Rect Rect; public float Score; }

        const int Size = 416;
        const int PersonClass = 0;
        const int NumClasses = 80;
        const float ScoreThreshold = 0.35f;
        const float CenterMargin = 0.02f;    // tolleranza attorno al mirino (in frazione d'immagine)
        const float HeadFraction = 0.18f;    // parte alta del riquadro considerata "testa"
        const float ResultLifetime = 0.5f;   // un risultato vale per mezzo secondo
        const int LayersPerFrame = 25;

        [SerializeField] ARCameraManager cameraManager;
        [SerializeField] string modelResource = "yolox_nano";

        public bool IsReady { get; private set; }
        public string Status { get; private set; } = "in avvio";
        public float Fps { get; private set; }
        public IReadOnlyList<Box> Boxes => boxes;

        public BodyZone ZoneUnderCrosshair => Time.time - lastResultTime <= ResultLifetime ? lastZone : BodyZone.None;

        public BodyZone ZoneAt(Vector2 p)
        {
            if (Time.time - lastResultTime > ResultLifetime) return BodyZone.None;
            var zone = BodyZone.None;
            foreach (var b in boxes)
            {
                var r = b.Rect;
                if (p.x < r.xMin - CenterMargin || p.x > r.xMax + CenterMargin ||
                    p.y < r.yMin - CenterMargin || p.y > r.yMax + CenterMargin) continue;
                if ((p.y - r.yMin) / Mathf.Max(1e-4f, r.height) < HeadFraction) return BodyZone.Head;
                zone = BodyZone.Body;
            }
            return zone;
        }

        Worker worker;
        float[] input;
        NativeArray<byte> rgba;
        readonly List<Box> boxes = new();
        BodyZone lastZone = BodyZone.None;
        float lastResultTime = -10;
        Vector2[] grid;
        float[] gridStride;

        void Start()
        {
            if (!cameraManager) cameraManager = FindAnyObjectByType<ARCameraManager>();
            try
            {
                var asset = Resources.Load<ModelAsset>(modelResource);
                if (!asset) { Status = "modello non trovato"; return; }
                worker = new Worker(ModelLoader.Load(asset), BackendType.CPU);
                input = new float[3 * Size * Size];
                BuildGrid();
                BodyDetection.Current = this;
                StartCoroutine(Loop());
            }
            catch (Exception e)
            {
                Status = "errore: " + e.Message;
                Debug.LogException(e);
            }
        }

        void BuildGrid()
        {
            int total = 0;
            foreach (int s in new[] { 8, 16, 32 }) total += (Size / s) * (Size / s);
            grid = new Vector2[total];
            gridStride = new float[total];
            int i = 0;
            foreach (int s in new[] { 8, 16, 32 })
            {
                int n = Size / s;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++, i++)
                    {
                        grid[i] = new Vector2(x, y);
                        gridStride[i] = s;
                    }
            }
        }

        IEnumerator Loop()
        {
            float lastDone = Time.realtimeSinceStartup;
            while (true)
            {
                yield return null;
                if (!cameraManager || !cameraManager.TryAcquireLatestCpuImage(out XRCpuImage image))
                {
                    Status = "in attesa della fotocamera";
                    continue;
                }

                float scale, contentW, contentH;
                using (image)
                {
                    if (!Prepare(image, out scale, out contentW, out contentH)) continue;
                }

                using var tensor = new Tensor<float>(new TensorShape(1, 3, Size, Size), input);
                var it = worker.ScheduleIterable(tensor);
                int steps = 0;
                while (it.MoveNext())
                    if (++steps % LayersPerFrame == 0) yield return null;

                var output = worker.PeekOutput() as Tensor<float>;
                if (output == null) { Status = "uscita del modello non valida"; continue; }
                using var cpu = output.ReadbackAndClone();
                Decode(cpu.DownloadToArray(), contentW, contentH);

                IsReady = true;
                Status = "attivo";
                float now = Time.realtimeSinceStartup;
                Fps = Mathf.Lerp(Fps, 1f / Mathf.Max(0.001f, now - lastDone), 0.3f);
                lastDone = now;
            }
        }

        /// <summary>Converte l'immagine della fotocamera in un tensore 416x416 BGR (0-255) con bande grigie (letterbox).</summary>
        bool Prepare(XRCpuImage image, out float scale, out float contentW, out float contentH)
        {
            scale = Mathf.Min((float)Size / image.width, (float)Size / image.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(image.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(image.height * scale));
            contentW = w;
            contentH = h;

            var conv = new XRCpuImage.ConversionParams(image, TextureFormat.RGBA32, XRCpuImage.Transformation.None)
            {
                outputDimensions = new Vector2Int(w, h),
            };
            int size = image.GetConvertedDataSize(conv);
            if (!rgba.IsCreated || rgba.Length != size)
            {
                if (rgba.IsCreated) rgba.Dispose();
                rgba = new NativeArray<byte>(size, Allocator.Persistent);
            }
            try { image.Convert(conv, rgba); }
            catch (Exception e) { Status = "conversione immagine fallita: " + e.Message; return false; }

            const float pad = 114f;
            int plane = Size * Size;
            Array.Fill(input, pad);
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                int dst = y * Size;
                for (int x = 0; x < w; x++)
                {
                    int s = row + x * 4;
                    int d = dst + x;
                    input[d] = rgba[s + 2];             // B
                    input[plane + d] = rgba[s + 1];     // G
                    input[2 * plane + d] = rgba[s];     // R
                }
            }
            return true;
        }

        void Decode(float[] o, float contentW, float contentH)
        {
            boxes.Clear();
            int stride = 5 + NumClasses;
            int n = grid.Length;
            BodyZone zone = BodyZone.None;
            for (int i = 0; i < n; i++)
            {
                int b = i * stride;
                float score = o[b + 4] * o[b + 5 + PersonClass];
                if (score < ScoreThreshold) continue;
                float st = gridStride[i];
                float cx = (o[b] + grid[i].x) * st;
                float cy = (o[b + 1] + grid[i].y) * st;
                float bw = Mathf.Exp(o[b + 2]) * st;
                float bh = Mathf.Exp(o[b + 3]) * st;
                // Coordinate normalizzate dell'immagine (0..1, y verso il basso).
                var r = Rect.MinMaxRect((cx - bw / 2) / contentW, (cy - bh / 2) / contentH,
                                        (cx + bw / 2) / contentW, (cy + bh / 2) / contentH);
                AddBox(r, score);

                if (0.5f >= r.xMin - CenterMargin && 0.5f <= r.xMax + CenterMargin &&
                    0.5f >= r.yMin - CenterMargin && 0.5f <= r.yMax + CenterMargin)
                {
                    bool head = (0.5f - r.yMin) / Mathf.Max(1e-4f, r.height) < HeadFraction;
                    if (head) zone = BodyZone.Head;
                    else if (zone == BodyZone.None) zone = BodyZone.Body;
                }
            }
            lastZone = zone;
            lastResultTime = Time.time;
        }

        /// <summary>Tiene solo il riquadro migliore tra quelli sovrapposti (NMS semplice).</summary>
        void AddBox(Rect r, float score)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                if (IoU(boxes[i].Rect, r) > 0.45f)
                {
                    if (score > boxes[i].Score) boxes[i] = new Box { Rect = r, Score = score };
                    return;
                }
            }
            boxes.Add(new Box { Rect = r, Score = score });
        }

        static float IoU(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin);
            float x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            float inter = Mathf.Max(0, x1 - x0) * Mathf.Max(0, y1 - y0);
            float uni = a.width * a.height + b.width * b.height - inter;
            return uni <= 0 ? 0 : inter / uni;
        }

        void OnDestroy()
        {
            worker?.Dispose();
            if (rgba.IsCreated) rgba.Dispose();
            if (ReferenceEquals(BodyDetection.Current, this)) BodyDetection.Current = new NullBodyDetector();
        }
    }
}

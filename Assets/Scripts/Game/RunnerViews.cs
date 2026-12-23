using System.Collections.Generic;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>A ground tile plus its drop-into-void / lift-into-sky animation state.</summary>
    public class TileView
    {
        public GameObject go;
        public Transform tr;
        public int row;
        public int lane;
        public char kind; // S, D, U
        public Vector3 basePos;
        public Vector3 baseScale = Vector3.one;
        public bool triggered;
        public bool active = true;
        public int state; // 0 wobble, 1 moving
        public float timer;
        public float moveTimer;
        public Vector3 vel;
        public Vector3 angular;
        public float seed;
        public float slideDir;    // v9: only slide into an empty neighbouring lane (never overlap an existing tile)
        public SlideData slide;   // v17: explicit configured motion; when set it overrides the legacy auto-slide visuals
        public TileEffectData fx; // v34: generic move/fly/fall/fly-in program evaluated from the chart beat

        public void Trigger()
        {
            if (triggered || !active || kind == 'S') return;
            triggered = true;
            state = 0;
            timer = 0f;
        }

        public void Tick(float dt)
        {
            if (!active || !triggered) return;
            timer += dt;
            if (state == 0)
            {
                if (kind == 'D')
                {
                    tr.localPosition = basePos + new Vector3(Mathf.Sin(timer * 78f + seed * 9f) * 0.085f, 0f, 0f);
                    tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(timer * 62f + seed) * 4.5f);
                    if (timer >= 0.15f)
                    {
                        state = 1;
                        moveTimer = 0f;
                        tr.localPosition = basePos;
                        tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(seed) * 5f);
                        float side = lane < 2 ? -1f : 1f;
                        vel = new Vector3(side * (0.35f + 0.25f * Mathf.Sin(seed * 4f)), 1.05f, -1.4f);
                        angular = new Vector3(200f + 110f * Mathf.Sin(seed), 80f + 60f * Mathf.Cos(seed * 2f), 260f + 120f * Mathf.Sin(seed * 3f));
                    }
                }
                else if (kind == 'X')
                {
                    // horizontal slider: a short warning shake (inside the 0.06 gap, so it never overlaps neighbours)
                    tr.localPosition = basePos + new Vector3(Mathf.Sin(timer * 84f + seed * 9f) * 0.024f, 0f, 0f);
                    tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(timer * 70f + seed) * 3.0f);
                    if (timer >= 0.12f)
                    {
                        state = 1;
                        moveTimer = 0f;
                        tr.localPosition = basePos;
                        tr.localRotation = Quaternion.identity;
                    }
                }
                else
                {
                    float p = Mathf.Clamp01(timer / 0.11f);
                    tr.localPosition = basePos + new Vector3(0f, 0.06f * Mathf.Sin(p * Mathf.PI), 0f);
                    tr.localScale = baseScale * (1f + 0.035f * Mathf.Sin(p * Mathf.PI));
                    if (timer >= 0.11f)
                    {
                        state = 1;
                        moveTimer = 0f;
                        vel = new Vector3(Mathf.Sin(seed * 3f) * 0.55f, 2.4f, 0.25f);
                        angular = new Vector3(50f + 40f * Mathf.Sin(seed), 90f, 120f + 70f * Mathf.Sin(seed * 2f));
                    }
                }
                return;
            }

            moveTimer += dt;
            if (kind == 'D')
            {
                vel.y -= 24f * dt;
                tr.localPosition += vel * dt;
                tr.Rotate(angular * dt, Space.Self);
                if (tr.localPosition.y < -12f)
                {
                    active = false;
                    go.SetActive(false);
                }
            }
            else if (kind == 'X')
            {
                // v9: slide ONLY toward an empty neighbouring lane (slideDir = -1/+1), never across/over an existing tile.
                float t = moveTimer;
                float dx = slideDir == 0f ? 0f : slideDir * (1f - Mathf.Cos(t * 4.8f));   // 0..2 units, one empty lane
                tr.localPosition = basePos + new Vector3(dx, 0f, 0f);
                tr.localRotation = Quaternion.identity;
                tr.localScale = baseScale * Mathf.Lerp(1f, 0.62f, Mathf.Clamp01(t / 1.8f));
                if (t >= 1.8f)
                {
                    active = false;
                    go.SetActive(false);
                }
            }
            else
            {
                vel.y += 14.5f * dt;
                var drift = new Vector3(Mathf.Sin(moveTimer * 4.4f + seed * 2f) * 1.9f, vel.y, 0.55f);
                tr.localPosition += drift * dt;
                tr.Rotate(angular * dt, Space.Self);
                float s = Mathf.Clamp01(1f - (moveTimer - 0.38f) * 1.35f);
                tr.localScale = baseScale * Mathf.Max(0.02f, s);
                if (s <= 0.03f || tr.localPosition.y > 18f)
                {
                    active = false;
                    go.SetActive(false);
                }
            }
        }
    }
    /// <summary>A blue or red light crystal in the world.</summary>
    public class NoteView
    {
        public int index;
        public NoteData data;
        public GameObject go;
        public Transform tr;
        public Transform cube;
        public SpriteRenderer halo;
        public SpriteRenderer core;
        public bool chord;
        public Transform chordAura;
        public float revealBeat;      // v7 tutorial: hide the note until its explanation subtitle has finished
        public int state; // 0 pending, 1 hit, 2 missed
        public float stateTime;
        public float baseY;
        public float phase;
        public Color mainColor;
        public HoldData hold;      // non-null => this crystal is the head of a red/blue HOLD
        public int holdSide = -1;
        public int holdKind = -1;
        public Transform ribbon;   // the long glowing band that runs from the held head towards the tail
    }

    /// <summary>v39: half-size yellow Drag-like note. Touch only — no click judgement.</summary>
    public class YellowView
    {
        public YellowData data;
        public GameObject go;
        public Transform tr;
        public Transform cube;
        public SpriteRenderer halo;
        public SpriteRenderer core;
        public int state; // 0 waiting, 1 auto-hit, 2 missed/fading
        public float stateTime;
        public float baseY;
        public float phase;
    }

    /// <summary>Pulsing arrows sitting on top of a jump pad tile.</summary>
    public class PadVisual
    {
        public int index;
        public PadData data;
        public int row;
        public int lane;
        public Transform arrow;
        public SpriteRenderer halo;
        public float phase;
        public float flash;
        public float revealBeat;      // v7 tutorial: hide jump pads until the pad-intro subtitle has finished
    }
}

const functions = require("firebase-functions");
const admin = require("firebase-admin");
const express = require("express");
const cors = require("cors");

admin.initializeApp();
const db = admin.firestore();

const app = express();
app.use(cors({ origin: true }));
app.use(express.json());

const TOKEN = functions.config().ingest?.token || "";

function authOk(req) {
  const a = req.get("authorization") || "";
  return TOKEN && a === `Bearer ${TOKEN}`;
}

app.post("/api/ingest", async (req, res) => {
  try {
    if (!authOk(req)) return res.status(401).json({ error: "Unauthorized" });
    const {
      timestamp, label, confidence,
      plantPct, stressPct, spots, wiltIdx,
      luxRaw, luxCal, factor
    } = req.body || {};
    const doc = {
      timestamp: timestamp ? new Date(timestamp) : new Date(),
      label: String(label || "unknown"),
      confidence: Number(confidence || 0),
      plantPct: Number(plantPct || 0),
      stressPct: Number(stressPct || 0),
      spots: Number(spots || 0),
      wiltIdx: Number(wiltIdx || 0),
      luxRaw: luxRaw != null ? Number(luxRaw) : null,
      luxCal: luxCal != null ? Number(luxCal) : null,
      factor:  factor != null ? Number(factor)  : null
    };
    const ref = await db.collection("plant_readings").add(doc);
    await db.collection("meta").doc("latest").set({ ...doc, _id: ref.id });
    res.json({ ok: true, id: ref.id });
  } catch (e) {
    console.error(e); res.status(500).json({ error: String(e.message || e) });
  }
});

app.get("/api/latest", async (_req, res) => {
  try {
    const snap = await db.collection("meta").doc("latest").get();
    if (!snap.exists) return res.json(null);
    const d = snap.data();
    res.json({ ...d, timestamp: d.timestamp?.toDate ? d.timestamp.toDate().toISOString() : d.timestamp });
  } catch (e) {
    console.error(e); res.status(500).json({ error: String(e.message || e) });
  }
});

app.get("/api/history", async (req, res) => {
  try {
    const limit = Math.min(parseInt(req.query.limit || "200", 10), 2000);
    const snap = await db.collection("plant_readings").orderBy("timestamp","desc").limit(limit).get();
    const rows = snap.docs.map(d => {
      const x = d.data();
      return { id: d.id, ...x, timestamp: x.timestamp?.toDate ? x.timestamp.toDate().toISOString() : x.timestamp };
    }).reverse();
    res.json(rows);
  } catch (e) {
    console.error(e); res.status(500).json({ error: String(e.message || e) });
  }
});

exports.api = functions.region("us-central1").https.onRequest(app);

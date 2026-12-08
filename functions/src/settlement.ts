import {
  DocumentReference,
  FieldValue,
  Firestore,
  QueryDocumentSnapshot,
} from "firebase-admin/firestore";

export type SeasonKind = "league_weekly" | "global_monthly";

export interface SettleOptions {
  kind: SeasonKind;
  seasonId: string;
  seasonNumber: number;
  maxScore: number;
  getReward: (rank: number) => number;
}

export interface SettleResult {
  seasonId: string;
  participants: number;
  rewardsCreated: number;
  skippedExisting: number;
}

const PAGE_SIZE = 400;

export async function settleLeaderboardSeason(
  db: Firestore,
  opts: SettleOptions
): Promise<SettleResult> {
  const entriesRef = db
    .collection("leaderboards")
    .doc(opts.seasonId)
    .collection("entries");

  let lastDoc: QueryDocumentSnapshot | null = null;
  let currentRank = 0;
  let rewardsCreated = 0;
  let skippedExisting = 0;

  while (true) {
    let query = entriesRef
      .orderBy("score", "desc")
      .orderBy("updatedAt", "asc")
      .limit(PAGE_SIZE);

    if (lastDoc !== null) {
      query = query.startAfter(lastDoc);
    }

    const snap = await query.get();
    if (snap.empty) {
      break;
    }

    const candidates: Array<{
      uid: string;
      rank: number;
      score: number;
      gems: number;
      inboxRef: DocumentReference;
    }> = [];

    for (const doc of snap.docs) {
      const data = doc.data();
      const uid =
        typeof data.uid === "string" && data.uid.trim().length > 0
          ? data.uid.trim()
          : doc.id;
      const rawScore = typeof data.score === "number" ? Math.floor(data.score) : 0;

      if (!uid || rawScore < 1 || rawScore > opts.maxScore) {
        continue;
      }

      currentRank += 1;
      const gems = opts.getReward(currentRank);
      if (gems <= 0) {
        continue;
      }

      const inboxRef = db
        .collection("players")
        .doc(uid)
        .collection("inbox")
        .doc(opts.seasonId);

      candidates.push({
        uid,
        rank: currentRank,
        score: rawScore,
        gems,
        inboxRef,
      });
    }

    if (candidates.length > 0) {
      const existingSnaps = await db.getAll(...candidates.map((c) => c.inboxRef));
      const batch = db.batch();
      let batchWrites = 0;

      for (let i = 0; i < candidates.length; i++) {
        if (existingSnaps[i].exists) {
          skippedExisting += 1;
          continue;
        }

        const c = candidates[i];
        batch.set(c.inboxRef, {
          rewardId: opts.seasonId,
          kind: opts.kind,
          seasonId: opts.seasonId,
          seasonNumber: opts.seasonNumber,
          rank: c.rank,
          score: c.score,
          gems: c.gems,
          claimed: false,
          createdAt: FieldValue.serverTimestamp(),
          claimedAt: null,
        });
        batchWrites += 1;
        rewardsCreated += 1;
      }

      if (batchWrites > 0) {
        await batch.commit();
      }
    }

    lastDoc = snap.docs[snap.docs.length - 1];
    if (snap.docs.length < PAGE_SIZE) {
      break;
    }
  }

  await db
    .collection("leaderboards")
    .doc(opts.seasonId)
    .set(
      {
        kind: opts.kind,
        seasonId: opts.seasonId,
        seasonNumber: opts.seasonNumber,
        totalParticipants: currentRank,
        settledAt: FieldValue.serverTimestamp(),
      },
      { merge: true }
    );

  const clockPatch: Record<string, unknown> = {
    serverTime: FieldValue.serverTimestamp(),
  };
  if (opts.kind === "league_weekly") {
    clockPatch.lastSettledWeeklySeason = opts.seasonNumber;
  } else {
    clockPatch.lastSettledMonthlySeason = opts.seasonNumber;
  }

  await db.collection("system").doc("seasonClock").set(clockPatch, { merge: true });

  return {
    seasonId: opts.seasonId,
    participants: currentRank,
    rewardsCreated,
    skippedExisting,
  };
}

(() => {
  "use strict";

  const rawText = document.getElementById("depgraph-data").textContent;
  const GRAPH = JSON.parse(rawText);

  // Fast lookup indices
  const nodeById = new Map();
  for (const n of GRAPH.nodes) nodeById.set(n.id, n);

  const edgeById = new Map();
  const outEdgesByNode = new Map();
  const inEdgesByNode = new Map();
  for (const e of GRAPH.edges) {
    edgeById.set(e.id, e);
    if (!outEdgesByNode.has(e.sourceId)) outEdgesByNode.set(e.sourceId, []);
    outEdgesByNode.get(e.sourceId).push(e);
    if (!inEdgesByNode.has(e.targetId)) inEdgesByNode.set(e.targetId, []);
    inEdgesByNode.get(e.targetId).push(e);
  }

  const depth1Groups = GRAPH.groups
    .filter(g => g.depth === 1)
    .sort((a, b) => a.path.localeCompare(b.path));
  const groupById = new Map();
  for (const g of GRAPH.groups) groupById.set(g.id, g);

  const projectToTopGroup = new Map();
  for (const n of GRAPH.nodes) {
    if (n.kind === "Project") {
      const top = n.directoryGroup || "root";
      const gId = top === "root" ? "group:root" : "group:" + top;
      projectToTopGroup.set(n.id, groupById.has(gId) ? gId : (depth1Groups[0]?.id || "group:root"));
    }
  }

  // Application State
  const state = {
    expandedGroups: new Set(),
    showExternal: false,
    includeTests: true,
    tfmFilter: "",
    solutionFilter: "",
    enabledKinds: new Set([
      "ProjectReference",
      "InternalPackageReference",
      "ExternalPackageReference",
      "ProducesPackage"
    ]),
    showConditional: true,
    showUnresolved: true,
    hlDirect: true,
    hlTransitive: true,
    hlReverse: true,
    hlIsolate: false,
    selectedType: null, // "node" | "group" | "edge" | "aggEdge"
    selectedId: null,
    selectedEdgeObj: null,
    hoverItem: null,
    camera: { x: 40, y: 40, scale: 1 },
    layout: {
      items: [],       // visual nodes (collapsed groups, expanded projects, external/special nodes)
      itemById: new Map(),
      frames: [],      // expanded group container frames
      edges: [],       // rendered edges (individual or aggregated)
      bounds: { minX: 0, minY: 0, maxX: 800, maxY: 600 }
    },
    highlights: {
      selected: null,
      direct: new Set(),
      transitive: new Set(),
      reverse: new Set(),
      activeEdgeKeys: new Set()
    },
    inspectorTab: "direct"
  };

  // Start expanded automatically for small repositories (<= 28 projects)
  if (GRAPH.summary.projectCount <= 28) {
    for (const g of depth1Groups) state.expandedGroups.add(g.id);
  }

  // DOM References
  const canvas = document.getElementById("graph-canvas");
  const ctx = canvas.getContext("2d");
  const stageEl = document.getElementById("canvas-stage");
  const searchInput = document.getElementById("search-input");
  const searchResults = document.getElementById("search-results");
  const tfmSelect = document.getElementById("tfm-select");
  const slnSelect = document.getElementById("sln-select");
  const btnExternal = document.getElementById("btn-external");
  const viewStatus = document.getElementById("view-status");
  const summaryBadge = document.getElementById("summary-badge");
  const inspTitle = document.getElementById("insp-title");
  const inspSubtitle = document.getElementById("insp-subtitle");
  const inspBody = document.getElementById("insp-body");
  const groupsListEl = document.getElementById("groups-list");
  const diagListEl = document.getElementById("diagnostics-list");
  const diagCodeSelect = document.getElementById("diag-code-select");

  // Populate static UI metadata
  function initUi() {
    const s = GRAPH.summary;
    summaryBadge.textContent = `${s.projectCount} projects · ${s.externalPackageCount} ext pkgs · ${s.totalEdges} edges`;

    // Edge counts
    const countIds = [
      ["ProjectReference", s.projectReferenceEdges],
      ["InternalPackageReference", s.internalPackageReferenceEdges],
      ["ExternalPackageReference", s.externalPackageReferenceEdges],
      ["TransitiveInternalPackageReference", s.transitiveInternalPackageEdges],
      ["TransitiveExternalPackageReference", s.transitiveExternalPackageEdges],
      ["conditional", s.conditionalInactiveEdges],
      ["unresolved", s.unresolvedEdges]
    ];
    for (const [id, val] of countIds) {
      const el = document.getElementById("cnt-" + id);
      if (el) el.textContent = String(val);
    }

    for (const tfm of (s.allTargetFrameworks || [])) {
      const opt = document.createElement("option");
      opt.value = tfm;
      opt.textContent = tfm;
      tfmSelect.appendChild(opt);
    }

    for (const sln of (GRAPH.solutions || [])) {
      const opt = document.createElement("option");
      opt.value = sln.relativePath;
      opt.textContent = `${sln.relativePath} (${sln.projectIds.length})`;
      slnSelect.appendChild(opt);
    }

    // Diagnostic codes
    const codeCounts = new Map();
    for (const d of (GRAPH.diagnostics || [])) {
      codeCounts.set(d.code, (codeCounts.get(d.code) || 0) + 1);
    }
    for (const [code, cnt] of [...codeCounts.entries()].sort((a, b) => a[0].localeCompare(b[0]))) {
      const opt = document.createElement("option");
      opt.value = code;
      opt.textContent = `${code} (${cnt})`;
      diagCodeSelect.appendChild(opt);
    }

    renderGroupsSidebar("");
    renderDiagnosticsSidebar("");
    renderDefaultInspector();
  }

  // Filtering helpers
  function isProjectIncluded(n) {
    if (n.kind !== "Project") return false;
    if (!state.includeTests && n.isTestProject) return false;
    if (state.tfmFilter && !(n.targetFrameworks || []).includes(state.tfmFilter)) return false;
    if (state.solutionFilter === "__outside__") {
      if ((n.solutions || []).length > 0) return false;
    } else if (state.solutionFilter) {
      if (!(n.solutions || []).includes(state.solutionFilter)) return false;
    }
    return true;
  }

  function isEdgeIncluded(e, visibleProjectIds) {
    if (e.kind === "PackageDependency") return false;
    if (!state.enabledKinds.has(e.kind)) return false;
    if (e.resolutionStatus === "ConditionalInactive" && !state.showConditional) return false;
    if ((e.resolutionStatus === "Unresolved" || e.resolutionStatus === "Ambiguous") && !state.showUnresolved) return false;
    if (state.tfmFilter && e.targetFrameworks && e.targetFrameworks.length > 0) {
      if (!e.targetFrameworks.includes(state.tfmFilter)) return false;
    }

    const src = nodeById.get(e.sourceId);
    const dst = nodeById.get(e.targetId);
    if (!src || !dst) return false;

    const srcOk = src.kind === "Project"
      ? visibleProjectIds.has(src.id)
      : (src.kind === "ExternalPackage" ? state.showExternal : true);
    const dstOk = dst.kind === "Project"
      ? visibleProjectIds.has(dst.id)
      : (dst.kind === "ExternalPackage" ? state.showExternal : true);

    return srcOk && dstOk;
  }

  // Compute direct, transitive, and reverse dependencies on the full underlying graph (respecting active filters)
  function computeHighlights(filteredEdges, visibleProjectIds) {
    const hl = {
      selected: state.selectedType === "node" || state.selectedType === "group" ? state.selectedId : null,
      direct: new Set(),
      transitive: new Set(),
      reverse: new Set(),
      activeEdgeKeys: new Set()
    };

    if (!hl.selected) {
      state.highlights = hl;
      return;
    }

    // Build adjacency over underlying visible nodes (or group members if a collapsed group is selected)
    let seedIds = [];
    if (state.selectedType === "group") {
      const g = groupById.get(state.selectedId);
      if (g) seedIds = g.projectIds.filter(id => visibleProjectIds.has(id));
    } else {
      seedIds = [state.selectedId];
    }
    const seedSet = new Set(seedIds);

    const outAdj = new Map();
    const inAdj = new Map();
    for (const e of filteredEdges) {
      if (!outAdj.has(e.sourceId)) outAdj.set(e.sourceId, []);
      outAdj.get(e.sourceId).push(e);
      if (!inAdj.has(e.targetId)) inAdj.set(e.targetId, []);
      inAdj.get(e.targetId).push(e);
    }

    // Direct outgoing
    const directTargets = new Set();
    for (const s of seedIds) {
      for (const e of (outAdj.get(s) || [])) {
        if (e.isDirect && !seedSet.has(e.targetId)) {
          directTargets.add(e.targetId);
          if (state.hlDirect) hl.direct.add(e.targetId);
        } else if (!e.isDirect && !seedSet.has(e.targetId) && state.hlTransitive) {
          hl.transitive.add(e.targetId);
        }
      }
    }

    // Transitive outgoing BFS
    if (state.hlTransitive) {
      const queue = [...directTargets];
      const visited = new Set([...seedSet, ...directTargets]);
      while (queue.length > 0) {
        const cur = queue.shift();
        for (const e of (outAdj.get(cur) || [])) {
          if (!visited.has(e.targetId)) {
            visited.add(e.targetId);
            hl.transitive.add(e.targetId);
            queue.push(e.targetId);
          }
        }
      }
    }

    // Reverse dependencies BFS (direct + transitive upstream dependents)
    if (state.hlReverse) {
      const queue = [...seedIds];
      const visited = new Set(seedIds);
      while (queue.length > 0) {
        const cur = queue.shift();
        for (const e of (inAdj.get(cur) || [])) {
          if (!visited.has(e.sourceId)) {
            visited.add(e.sourceId);
            hl.reverse.add(e.sourceId);
            queue.push(e.sourceId);
          }
        }
      }
    }

    state.highlights = hl;
  }

  // Deterministic Layered Layout Engine (supports mixed collapsed & expanded groups cleanly!)
  function rebuildLayout(refit = false) {
    const visibleProjects = GRAPH.nodes.filter(isProjectIncluded);
    const visibleProjectIds = new Set(visibleProjects.map(p => p.id));
    const filteredEdges = GRAPH.edges.filter(e => isEdgeIncluded(e, visibleProjectIds));

    computeHighlights(filteredEdges, visibleProjectIds);

    // Map each underlying nodeId -> its visual representative item ID
    const visualIdForNode = new Map();
    const groupsWithVisibleProjects = new Map();

    for (const p of visibleProjects) {
      const gId = projectToTopGroup.get(p.id) || "group:root";
      if (!groupsWithVisibleProjects.has(gId)) groupsWithVisibleProjects.set(gId, []);
      groupsWithVisibleProjects.get(gId).push(p);

      if (state.expandedGroups.has(gId)) {
        visualIdForNode.set(p.id, p.id);
      } else {
        visualIdForNode.set(p.id, gId);
      }
    }

    // Referenced non-project nodes (ExternalPackage, InternalPackage, UnresolvedProject)
    const visibleExtraNodeIds = new Set();
    for (const e of filteredEdges) {
      const s = nodeById.get(e.sourceId);
      const t = nodeById.get(e.targetId);
      if (s && s.kind !== "Project") visibleExtraNodeIds.add(s.id);
      if (t && t.kind !== "Project") visibleExtraNodeIds.add(t.id);
    }
    for (const id of visibleExtraNodeIds) visualIdForNode.set(id, id);

    // Build visual macro-units for layered layout (each top-level group is a macro-unit; external/special nodes sit in a rightmost lane)
    const groupIdsOrdered = [...groupsWithVisibleProjects.keys()].sort((a, b) => a.localeCompare(b));

    // Compute inter-group edges for macro layering
    const macroEdgePairs = new Set();
    for (const e of filteredEdges) {
      const s = nodeById.get(e.sourceId);
      const t = nodeById.get(e.targetId);
      if (s?.kind === "Project" && t?.kind === "Project") {
        const sg = projectToTopGroup.get(s.id);
        const tg = projectToTopGroup.get(t.id);
        if (sg && tg && sg !== tg) macroEdgePairs.add(sg + "||" + tg);
      }
    }

    const layers = computeTopologicalLayers(
      groupIdsOrdered,
      [...macroEdgePairs].map(p => p.split("||"))
    );

    // Compute dimensions for each macro unit (collapsed card vs expanded cluster frame)
    const macroDims = new Map();
    const NODE_W = 196;
    const NODE_H = 38;
    const CARD_W = 220;
    const CARD_H = 62;
    const INNER_GAP_X = 12;
    const INNER_GAP_Y = 10;
    const FRAME_PAD = 14;
    const FRAME_HDR = 34;

    for (const gId of groupIdsOrdered) {
      const members = groupsWithVisibleProjects.get(gId).sort((a, b) => a.name.localeCompare(b.name));
      if (!state.expandedGroups.has(gId)) {
        macroDims.set(gId, { expanded: false, w: CARD_W, h: CARD_H, members });
      } else {
        const innerCols = Math.min(3, Math.max(1, Math.ceil(Math.sqrt(members.length))));
        const innerRows = Math.ceil(members.length / innerCols);
        const w = Math.max(CARD_W, FRAME_PAD * 2 + innerCols * NODE_W + Math.max(0, innerCols - 1) * INNER_GAP_X);
        const h = FRAME_HDR + FRAME_PAD + innerRows * NODE_H + Math.max(0, innerRows - 1) * INNER_GAP_Y + FRAME_PAD;
        macroDims.set(gId, { expanded: true, w, h, innerCols, members });
      }
    }

    const COL_GAP = 110;
    const ROW_GAP = 26;
    const items = [];
    const itemById = new Map();
    const frames = [];

    let curX = 50;
    let maxY = 100;

    for (let col = 0; col < layers.length; col++) {
      const layer = layers[col];
      let colW = 0;
      let curY = 50;
      for (const gId of layer) {
        const dim = macroDims.get(gId);
        colW = Math.max(colW, dim.w);
      }

      for (const gId of layer) {
        const dim = macroDims.get(gId);
        const g = groupById.get(gId) || { id: gId, name: gId, path: gId, isSubmodule: false, projectIds: dim.members.map(m => m.id) };

        if (!dim.expanded) {
          const item = {
            id: gId,
            type: "group",
            label: g.path || g.name,
            sublabel: `${dim.members.length} ${dim.members.length === 1 ? "project" : "projects"}${g.isSubmodule ? " · submodule" : ""}`,
            isSubmodule: !!g.isSubmodule,
            memberIds: dim.members.map(m => m.id),
            x: curX,
            y: curY,
            w: dim.w,
            h: dim.h,
            groupData: g
          };
          items.push(item);
          itemById.set(item.id, item);
        } else {
          frames.push({
            id: gId,
            label: `${g.path || g.name} (${dim.members.length})`,
            isSubmodule: !!g.isSubmodule,
            x: curX,
            y: curY,
            w: dim.w,
            h: dim.h,
            groupData: g
          });

          for (let i = 0; i < dim.members.length; i++) {
            const m = dim.members[i];
            const r = Math.floor(i / dim.innerCols);
            const c = i % dim.innerCols;
            const item = {
              id: m.id,
              type: "node",
              node: m,
              label: m.name,
              sublabel: (m.targetFrameworks || []).slice(0, 2).join(", ") || m.projectKind,
              x: curX + FRAME_PAD + c * (NODE_W + INNER_GAP_X),
              y: curY + FRAME_HDR + FRAME_PAD + r * (NODE_H + INNER_GAP_Y),
              w: NODE_W,
              h: NODE_H
            };
            items.push(item);
            itemById.set(item.id, item);
          }
        }

        curY += dim.h + ROW_GAP;
      }

      maxY = Math.max(maxY, curY);
      curX += colW + COL_GAP;
    }

    // Place extra nodes (External NuGet, Ambiguous Internal, Unresolved) in rightmost column(s)
    if (visibleExtraNodeIds.size > 0) {
      const extras = [...visibleExtraNodeIds]
        .map(id => nodeById.get(id))
        .sort((a, b) => a.kind.localeCompare(b.kind) || a.name.localeCompare(b.name));
      const extCols = Math.max(1, Math.min(4, Math.ceil(extras.length / 22)));
      const extW = 190;
      const extH = 34;
      for (let i = 0; i < extras.length; i++) {
        const n = extras[i];
        const colIdx = Math.floor(i / Math.ceil(extras.length / extCols));
        const rowIdx = i % Math.ceil(extras.length / extCols);
        const item = {
          id: n.id,
          type: "node",
          node: n,
          label: n.name,
          sublabel: n.kind === "ExternalPackage"
            ? (n.observedVersions?.length === 1 ? n.observedVersions[0] : `${n.observedVersions?.length || 0} versions`)
            : n.kind,
          x: curX + colIdx * (extW + 16),
          y: 50 + rowIdx * (extH + 10),
          w: extW,
          h: extH
        };
        items.push(item);
        itemById.set(item.id, item);
        maxY = Math.max(maxY, item.y + extH + 30);
      }
      curX += extCols * (extW + 16) + 60;
    }

    // Build visual edges (aggregate edges between collapsed groups or between collapsed group & node)
    const visualEdgeMap = new Map();
    for (const e of filteredEdges) {
      const vs = visualIdForNode.get(e.sourceId);
      const vt = visualIdForNode.get(e.targetId);
      if (!vs || !vt || vs === vt) continue;
      if (!itemById.has(vs) || !itemById.has(vt)) continue;

      const isIndividual = (vs === e.sourceId && vt === e.targetId);
      const key = isIndividual ? e.id : `agg:${vs}->${vt}`;
      if (!visualEdgeMap.has(key)) {
        visualEdgeMap.set(key, {
          key,
          sourceId: vs,
          targetId: vt,
          isAggregated: !isIndividual,
          rawEdges: [],
          primaryKind: e.kind,
          hasProj: false,
          hasIntPkg: false,
          hasExtPkg: false,
          hasTransitive: false,
          hasUnresolved: false,
          hasConditional: false
        });
      }
      const ve = visualEdgeMap.get(key);
      ve.rawEdges.push(e);
      if (e.kind === "ProjectReference") ve.hasProj = true;
      else if (e.kind === "InternalPackageReference") ve.hasIntPkg = true;
      else if (e.kind === "ExternalPackageReference") ve.hasExtPkg = true;
      else if (!e.isDirect) ve.hasTransitive = true;
      if (e.resolutionStatus === "Unresolved" || e.resolutionStatus === "Ambiguous") ve.hasUnresolved = true;
      if (e.resolutionStatus === "ConditionalInactive") ve.hasConditional = true;
    }

    let renderedEdges = [...visualEdgeMap.values()];

    // Optional isolation mode ("Focus Connected Only")
    if (state.hlIsolate && state.highlights.selected) {
      const keepVisualIds = new Set([state.highlights.selected]);
      const checkKeep = (idSet) => {
        for (const uid of idSet) {
          const vid = visualIdForNode.get(uid);
          if (vid) keepVisualIds.add(vid);
        }
      };
      checkKeep(state.highlights.direct);
      checkKeep(state.highlights.transitive);
      checkKeep(state.highlights.reverse);

      renderedEdges = renderedEdges.filter(ve => keepVisualIds.has(ve.sourceId) && keepVisualIds.has(ve.targetId));
    }

    state.layout = {
      items,
      itemById,
      frames,
      edges: renderedEdges,
      bounds: { minX: 20, minY: 20, maxX: Math.max(curX, 600), maxY: Math.max(maxY, 400) },
      visibleProjectCount: visibleProjects.length,
      filteredEdgeCount: filteredEdges.length
    };

    viewStatus.textContent =
      `${visibleProjects.length} projects · ${items.length} visible nodes · ${renderedEdges.length} links` +
      (state.expandedGroups.size === 0 ? " (Overview)" : ` (${state.expandedGroups.size}/${depth1Groups.length} groups expanded)`);

    renderGroupsSidebar(document.getElementById("group-filter-input").value);

    if (refit) fitToScreen();
    else draw();
  }

  function computeTopologicalLayers(ids, edgePairs) {
    if (ids.length === 0) return [];
    const outAdj = new Map(ids.map(id => [id, []]));
    const inDeg = new Map(ids.map(id => [id, 0]));
    for (const [s, d] of edgePairs) {
      if (s === d || !outAdj.has(s) || !outAdj.has(d)) continue;
      outAdj.get(s).push(d);
      inDeg.set(d, inDeg.get(d) + 1);
    }

    const rank = new Map(ids.map(id => [id, 0]));
    const queue = ids.filter(id => inDeg.get(id) === 0);
    const visited = new Set();

    while (visited.size < ids.length) {
      if (queue.length === 0) {
        const next = ids
          .filter(id => !visited.has(id))
          .sort((a, b) => inDeg.get(a) - inDeg.get(b) || a.localeCompare(b))[0];
        queue.push(next);
      }
      const u = queue.shift();
      if (visited.has(u)) continue;
      visited.add(u);
      for (const v of outAdj.get(u)) {
        if (!visited.has(v)) {
          rank.set(v, Math.max(rank.get(v), rank.get(u) + 1));
          inDeg.set(v, inDeg.get(v) - 1);
          if (inDeg.get(v) <= 0) queue.push(v);
        }
      }
    }

    const maxRank = Math.max(0, ...rank.values());
    const layers = Array.from({ length: maxRank + 1 }, () => []);
    for (const id of ids) layers[rank.get(id)].push(id);

    // Two barycenter sweeps to reduce crossings
    const inAdj = new Map(ids.map(id => [id, []]));
    for (const [s, d] of edgePairs) {
      if (inAdj.has(d)) inAdj.get(d).push(s);
    }
    for (let pass = 0; pass < 2; pass++) {
      for (let col = 1; col < layers.length; col++) {
        const prevPos = new Map(layers[col - 1].map((id, i) => [id, i]));
        layers[col].sort((a, b) => {
          const avg = (id) => {
            const ps = (inAdj.get(id) || []).filter(p => prevPos.has(p)).map(p => prevPos.get(p));
            return ps.length ? ps.reduce((x, y) => x + y, 0) / ps.length : 1e9;
          };
          return avg(a) - avg(b) || a.localeCompare(b);
        });
      }
    }
    return layers.filter(l => l.length > 0);
  }

  // Color / style helpers
  function getVisualEdgeStyle(ve) {
    if (ve.hasUnresolved) return { color: "#dc2626", dash: [4, 3], width: 1.8 };
    if (ve.hasConditional && !ve.hasProj && !ve.hasIntPkg && !ve.hasExtPkg) return { color: "#0891b2", dash: [6, 4], width: 1.3 };
    if (ve.isAggregated) {
      const w = Math.min(3.8, 1.3 + Math.log2(ve.rawEdges.length + 1) * 0.55);
      if (ve.hasProj && ve.hasIntPkg) return { color: "#0f766e", dash: [], width: w };
      if (ve.hasIntPkg) return { color: "#7c3aed", dash: [6, 4], width: w };
      if (ve.hasProj) return { color: "#2563eb", dash: [], width: w };
      return { color: "#64748b", dash: [3, 3], width: Math.min(2.4, w) };
    }
    const e = ve.rawEdges[0];
    switch (e.kind) {
      case "ProjectReference": return { color: "#2563eb", dash: [], width: 1.6 };
      case "InternalPackageReference": return { color: "#7c3aed", dash: [6, 4], width: 1.5 };
      case "ExternalPackageReference": return { color: "#64748b", dash: [2, 3], width: 1.1 };
      case "TransitiveInternalPackageReference": return { color: "#d97706", dash: [5, 3], width: 1.1 };
      case "TransitiveExternalPackageReference": return { color: "#94a3b8", dash: [2, 3], width: 0.9 };
      default: return { color: "#64748b", dash: [], width: 1.1 };
    }
  }

  function classifyVisualItemHighlight(item) {
    const hl = state.highlights;
    if (!hl.selected) return "normal";
    if (item.id === hl.selected) return "selected";

    const idsToCheck = item.type === "group" ? item.memberIds : [item.id];
    for (const id of idsToCheck) if (hl.direct.has(id)) return "direct";
    for (const id of idsToCheck) if (hl.reverse.has(id)) return "reverse";
    for (const id of idsToCheck) if (hl.transitive.has(id)) return "transitive";
    return "dim";
  }

  function edgeCurvePoints(ve) {
    const s = state.layout.itemById.get(ve.sourceId);
    const t = state.layout.itemById.get(ve.targetId);
    if (!s || !t) return null;

    if (t.x >= s.x + s.w - 10) {
      const x1 = s.x + s.w;
      const y1 = s.y + s.h / 2;
      const x2 = t.x;
      const y2 = t.y + t.h / 2;
      const dx = Math.max(40, (x2 - x1) * 0.45);
      return { kind: "cubic", x1, y1, cx1: x1 + dx, cy1: y1, cx2: x2 - dx, cy2: y2, x2, y2, midX: (x1 + x2) / 2, midY: (y1 + y2) / 2 };
    } else {
      const x1 = s.x + s.w * 0.5;
      const y1 = s.y;
      const x2 = t.x + t.w * 0.5;
      const y2 = t.y;
      const midX = (x1 + x2) / 2;
      const cy = Math.min(y1, y2) - 34;
      return { kind: "quad", x1, y1, cx: midX, cy, x2, y2, midX, midY: (y1 + 2 * cy + y2) / 4 };
    }
  }

  // Canvas Drawing
  function resizeCanvas() {
    const dpr = window.devicePixelRatio || 1;
    const rect = stageEl.getBoundingClientRect();
    canvas.width = Math.max(1, Math.floor(rect.width * dpr));
    canvas.height = Math.max(1, Math.floor(rect.height * dpr));
    draw();
  }

  function draw() {
    const dpr = window.devicePixelRatio || 1;
    const w = canvas.width / dpr;
    const h = canvas.height / dpr;

    ctx.save();
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);

    ctx.translate(state.camera.x, state.camera.y);
    ctx.scale(state.camera.scale, state.camera.scale);

    // 1. Expanded group frames
    for (const f of state.layout.frames) {
      ctx.save();
      roundRect(ctx, f.x, f.y, f.w, f.h, 10);
      ctx.fillStyle = f.isSubmodule ? "rgba(238, 242, 255, 0.55)" : "rgba(241, 245, 249, 0.72)";
      ctx.fill();
      ctx.strokeStyle = f.isSubmodule ? "#a5b4fc" : "#cbd5e1";
      ctx.lineWidth = 1.4;
      ctx.stroke();

      // Frame title bar
      ctx.fillStyle = "#1e293b";
      ctx.font = "700 12px -apple-system, Segoe UI, sans-serif";
      ctx.fillText(truncate(f.label, 38), f.x + 12, f.y + 21);

      // Collapse [-] button
      const bx = f.x + f.w - 26;
      const by = f.y + 8;
      roundRect(ctx, bx, by, 18, 18, 4);
      ctx.fillStyle = "#ffffff";
      ctx.fill();
      ctx.strokeStyle = "#94a3b8";
      ctx.lineWidth = 1;
      ctx.stroke();
      ctx.fillStyle = "#334155";
      ctx.font = "700 13px sans-serif";
      ctx.fillText("−", bx + 5, by + 13);
      ctx.restore();
    }

    const hasSelection = !!state.highlights.selected || state.selectedType === "edge" || state.selectedType === "aggEdge";

    // 2. Edges
    for (const ve of state.layout.edges) {
      const geom = edgeCurvePoints(ve);
      if (!geom) continue;
      const st = getVisualEdgeStyle(ve);

      const isSelectedEdge = (state.selectedEdgeObj && state.selectedEdgeObj.key === ve.key);
      let emphasis = "normal";
      if (isSelectedEdge) {
        emphasis = "selected";
      } else if (state.highlights.selected) {
        const sItem = state.layout.itemById.get(ve.sourceId);
        const tItem = state.layout.itemById.get(ve.targetId);
        const sh = sItem ? classifyVisualItemHighlight(sItem) : "dim";
        const th = tItem ? classifyVisualItemHighlight(tItem) : "dim";
        if ((sh === "selected" && (th === "direct" || th === "transitive")) ||
            (th === "selected" && sh === "reverse")) {
          emphasis = th === "selected" ? "reverse" : "direct";
        } else if (sh !== "dim" && th !== "dim") {
          emphasis = "secondary";
        } else {
          emphasis = "dim";
        }
      } else if (hasSelection) {
        emphasis = "dim";
      }

      ctx.save();
      ctx.beginPath();
      ctx.moveTo(geom.x1, geom.y1);
      if (geom.kind === "cubic") {
        ctx.bezierCurveTo(geom.cx1, geom.cy1, geom.cx2, geom.cy2, geom.x2, geom.y2);
      } else {
        ctx.quadraticCurveTo(geom.cx, geom.cy, geom.x2, geom.y2);
      }

      ctx.setLineDash(st.dash);
      if (emphasis === "selected") {
        ctx.strokeStyle = "#1d4ed8";
        ctx.lineWidth = Math.max(3, st.width + 1.2);
        ctx.globalAlpha = 1;
      } else if (emphasis === "reverse") {
        ctx.strokeStyle = "#059669";
        ctx.lineWidth = Math.max(2.2, st.width + 0.5);
        ctx.globalAlpha = 0.95;
      } else if (emphasis === "direct") {
        ctx.strokeStyle = st.color;
        ctx.lineWidth = Math.max(2.2, st.width + 0.5);
        ctx.globalAlpha = 0.95;
      } else if (emphasis === "secondary") {
        ctx.strokeStyle = st.color;
        ctx.lineWidth = st.width;
        ctx.globalAlpha = 0.55;
      } else if (emphasis === "dim") {
        ctx.strokeStyle = "#cbd5e1";
        ctx.lineWidth = 0.85;
        ctx.globalAlpha = 0.25;
      } else {
        ctx.strokeStyle = st.color;
        ctx.lineWidth = st.width;
        ctx.globalAlpha = state.layout.edges.length > 400 ? 0.36 : 0.72;
      }
      ctx.stroke();

      // Arrowhead
      if (emphasis !== "dim" || state.layout.edges.length < 250) {
        const angle = geom.kind === "cubic"
          ? Math.atan2(geom.y2 - geom.cy2, geom.x2 - geom.cx2)
          : Math.atan2(geom.y2 - geom.cy, geom.x2 - geom.cx);
        drawArrow(ctx, geom.x2, geom.y2, angle, ctx.strokeStyle, emphasis === "dim" ? 5 : 7);
      }

      // Count pill on aggregated edges when zoomed in enough
      if (ve.isAggregated && state.camera.scale > 0.42 && emphasis !== "dim") {
        const txt = String(ve.rawEdges.length);
        const pw = Math.max(18, txt.length * 6.5 + 8);
        roundRect(ctx, geom.midX - pw / 2, geom.midY - 8, pw, 16, 8);
        ctx.fillStyle = "#ffffff";
        ctx.globalAlpha = 0.95;
        ctx.fill();
        ctx.setLineDash([]);
        ctx.strokeStyle = emphasis === "selected" ? "#1d4ed8" : st.color;
        ctx.lineWidth = 1;
        ctx.stroke();
        ctx.fillStyle = emphasis === "selected" ? "#1d4ed8" : st.color;
        ctx.font = "700 9.5px -apple-system, Segoe UI, sans-serif";
        ctx.textAlign = "center";
        ctx.fillText(txt, geom.midX, geom.midY + 3.2);
        ctx.textAlign = "left";
      }
      ctx.restore();
    }

    // 3. Nodes & Collapsed Group Cards
    for (const item of state.layout.items) {
      const hlKind = classifyVisualItemHighlight(item);
      ctx.save();
      if (hlKind === "dim") ctx.globalAlpha = 0.25;

      let fill = "#eff6ff", border = "#3b82f6", accent = "#2563eb", radius = 8;
      if (item.type === "group") {
        fill = item.isSubmodule ? "#eef2ff" : "#ecfdf5";
        border = item.isSubmodule ? "#4f46e5" : "#059669";
        accent = item.isSubmodule ? "#6366f1" : "#10b981";
        radius = 10;
      } else {
        const n = item.node;
        if (n.kind === "ExternalPackage") { fill = "#ffffff"; border = "#64748b"; accent = "#94a3b8"; radius = 16; }
        else if (n.kind === "InternalPackage") { fill = "#fef3c7"; border = "#d97706"; accent = "#f59e0b"; radius = 10; }
        else if (n.kind === "UnresolvedProject") { fill = "#fee2e2"; border = "#dc2626"; accent = "#ef4444"; radius = 8; }
        else if (n.projectKind === "Executable") { fill = "#ecfdf5"; border = "#10b981"; accent = "#059669"; }
        else if (n.projectKind === "Web") { fill = "#f0fdfa"; border = "#0d9488"; accent = "#0d9488"; }
        else if (n.projectKind === "Test") { fill = "#fefce8"; border = "#ca8a04"; accent = "#eab308"; }
        else if (n.projectKind === "Generator") { fill = "#faf5ff"; border = "#9333ea"; accent = "#9333ea"; }
      }

      if (hlKind === "selected") { border = "#1d4ed8"; }
      else if (hlKind === "direct") { border = "#2563eb"; }
      else if (hlKind === "transitive") { border = "#d97706"; }
      else if (hlKind === "reverse") { border = "#059669"; }

      roundRect(ctx, item.x, item.y, item.w, item.h, radius);
      ctx.fillStyle = fill;
      ctx.fill();
      ctx.lineWidth = hlKind === "selected" ? 3 : (hlKind !== "normal" && hlKind !== "dim" ? 2.2 : 1.4);
      ctx.strokeStyle = border;
      ctx.stroke();

      if (item.type === "group") {
        // Left accent stripe
        roundRect(ctx, item.x, item.y, 6, item.h, 3);
        ctx.fillStyle = accent;
        ctx.fill();

        ctx.fillStyle = "#0f172a";
        ctx.font = "700 12.5px -apple-system, Segoe UI, sans-serif";
        ctx.fillText(truncate(item.label, 24), item.x + 14, item.y + 26);

        ctx.fillStyle = "#475569";
        ctx.font = "400 10.5px -apple-system, Segoe UI, sans-serif";
        ctx.fillText(truncate(item.sublabel, 28), item.x + 14, item.y + 45);

        // Expand [+] button
        const bx = item.x + item.w - 25;
        const by = item.y + 8;
        roundRect(ctx, bx, by, 17, 17, 4);
        ctx.fillStyle = "#ffffff";
        ctx.fill();
        ctx.strokeStyle = border;
        ctx.lineWidth = 1;
        ctx.stroke();
        ctx.fillStyle = border;
        ctx.font = "700 13px sans-serif";
        ctx.fillText("+", bx + 4.5, by + 13);
      } else {
        ctx.fillStyle = "#0f172a";
        ctx.font = "600 11px -apple-system, Segoe UI, sans-serif";
        ctx.fillText(truncate(item.label, 25), item.x + 10, item.y + 16);

        ctx.fillStyle = "#64748b";
        ctx.font = "400 9.5px -apple-system, Segoe UI, sans-serif";
        ctx.fillText(truncate(item.sublabel || "", 28), item.x + 10, item.y + 30);
      }

      ctx.restore();
    }

    ctx.restore();
  }

  function roundRect(c, x, y, w, h, r) {
    c.beginPath();
    c.moveTo(x + r, y);
    c.lineTo(x + w - r, y);
    c.quadraticCurveTo(x + w, y, x + w, y + r);
    c.lineTo(x + w, y + h - r);
    c.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
    c.lineTo(x + r, y + h);
    c.quadraticCurveTo(x, y + h, x, y + h - r);
    c.lineTo(x, y + r);
    c.quadraticCurveTo(x, y, x + r, y);
    c.closePath();
  }

  function drawArrow(c, x, y, angle, color, size) {
    c.save();
    c.translate(x, y);
    c.rotate(angle);
    c.beginPath();
    c.moveTo(0, 0);
    c.lineTo(-size, -size * 0.48);
    c.lineTo(-size, size * 0.48);
    c.closePath();
    c.fillStyle = color;
    c.fill();
    c.restore();
  }

  function truncate(s, max) {
    return !s ? "" : (s.length <= max ? s : s.slice(0, max - 1) + "…");
  }

  // Coordinate conversions & Hit-testing
  function screenToWorld(clientX, clientY) {
    const rect = canvas.getBoundingClientRect();
    const sx = clientX - rect.left;
    const sy = clientY - rect.top;
    return {
      x: (sx - state.camera.x) / state.camera.scale,
      y: (sy - state.camera.y) / state.camera.scale
    };
  }

  function hitTest(wx, wy) {
    // 1. Check expanded frame collapse buttons
    for (let i = state.layout.frames.length - 1; i >= 0; i--) {
      const f = state.layout.frames[i];
      const bx = f.x + f.w - 26;
      const by = f.y + 8;
      if (wx >= bx && wx <= bx + 18 && wy >= by && wy <= by + 18) {
        return { kind: "collapseBtn", frame: f };
      }
    }

    // 2. Check nodes & collapsed groups (topmost first)
    for (let i = state.layout.items.length - 1; i >= 0; i--) {
      const item = state.layout.items[i];
      if (wx >= item.x && wx <= item.x + item.w && wy >= item.y && wy <= item.y + item.h) {
        if (item.type === "group") {
          const bx = item.x + item.w - 25;
          const by = item.y + 8;
          if (wx >= bx && wx <= bx + 17 && wy >= by && wy <= by + 17) {
            return { kind: "expandBtn", item };
          }
        }
        return { kind: "item", item };
      }
    }

    // 3. Check edges (distance to sampled curve points)
    let bestEdge = null;
    let bestDist = 9 / Math.max(0.35, state.camera.scale);
    for (const ve of state.layout.edges) {
      const geom = edgeCurvePoints(ve);
      if (!geom) continue;
      // Quick pill check on aggregated edges
      if (ve.isAggregated) {
        const dMid = Math.hypot(wx - geom.midX, wy - geom.midY);
        if (dMid < 14) return { kind: "edge", edge: ve };
      }
      const steps = 12;
      for (let s = 1; s < steps; s++) {
        const t = s / steps;
        let px, py;
        if (geom.kind === "cubic") {
          const mt = 1 - t;
          px = mt * mt * mt * geom.x1 + 3 * mt * mt * t * geom.cx1 + 3 * mt * t * t * geom.cx2 + t * t * t * geom.x2;
          py = mt * mt * mt * geom.y1 + 3 * mt * mt * t * geom.cy1 + 3 * mt * t * t * geom.cy2 + t * t * t * geom.y2;
        } else {
          const mt = 1 - t;
          px = mt * mt * geom.x1 + 2 * mt * t * geom.cx + t * t * geom.x2;
          py = mt * mt * geom.y1 + 2 * mt * t * geom.cy + t * t * geom.y2;
        }
        const d = Math.hypot(wx - px, wy - py);
        if (d < bestDist) {
          bestDist = d;
          bestEdge = ve;
        }
      }
    }
    if (bestEdge) return { kind: "edge", edge: bestEdge };

    // 4. Expanded frame header click selects group
    for (let i = state.layout.frames.length - 1; i >= 0; i--) {
      const f = state.layout.frames[i];
      if (wx >= f.x && wx <= f.x + f.w && wy >= f.y && wy <= f.y + 32) {
        return { kind: "frame", frame: f };
      }
    }
    return null;
  }

  // Camera controls
  function fitToScreen() {
    const rect = stageEl.getBoundingClientRect();
    const b = state.layout.bounds;
    const bw = Math.max(100, b.maxX - b.minX + 60);
    const bh = Math.max(100, b.maxY - b.minY + 60);
    const scale = Math.min(1.15, Math.max(0.12, Math.min(rect.width / bw, rect.height / bh) * 0.94));
    state.camera.scale = scale;
    state.camera.x = (rect.width - bw * scale) / 2 - b.minX * scale + 30 * scale;
    state.camera.y = (rect.height - bh * scale) / 2 - b.minY * scale + 30 * scale;
    draw();
  }

  function focusItem(itemId) {
    const item = state.layout.itemById.get(itemId);
    if (!item) return;
    const rect = stageEl.getBoundingClientRect();
    const targetScale = Math.max(state.camera.scale, 0.95);
    state.camera.scale = Math.min(1.5, targetScale);
    state.camera.x = rect.width / 2 - (item.x + item.w / 2) * state.camera.scale;
    state.camera.y = rect.height / 2 - (item.y + item.h / 2) * state.camera.scale;
    draw();
  }

  function zoomBy(factor, clientX, clientY) {
    const rect = canvas.getBoundingClientRect();
    const sx = clientX !== undefined ? clientX - rect.left : rect.width / 2;
    const sy = clientY !== undefined ? clientY - rect.top : rect.height / 2;
    const prevScale = state.camera.scale;
    const nextScale = Math.max(0.08, Math.min(3.5, prevScale * factor));
    state.camera.x = sx - (sx - state.camera.x) * (nextScale / prevScale);
    state.camera.y = sy - (sy - state.camera.y) * (nextScale / prevScale);
    state.camera.scale = nextScale;
    draw();
  }

  // Selection & Inspector rendering
  function selectNodeById(nodeId, center = false) {
    const n = nodeById.get(nodeId);
    if (!n) return;

    if (n.kind === "ExternalPackage" && !state.showExternal) {
      state.showExternal = true;
      updateExternalButton();
    }
    if (n.kind === "Project") {
      const gId = projectToTopGroup.get(n.id);
      if (gId) state.expandedGroups.add(gId);
    }

    state.selectedType = "node";
    state.selectedId = n.id;
    state.selectedEdgeObj = null;
    rebuildLayout(false);
    renderNodeInspector(n);
    if (center) focusItem(n.id);
  }

  function selectGroupById(groupId) {
    const g = groupById.get(groupId);
    if (!g) return;
    state.selectedType = "group";
    state.selectedId = g.id;
    state.selectedEdgeObj = null;
    rebuildLayout(false);
    renderGroupInspector(g);
  }

  function selectVisualEdge(ve) {
    state.selectedType = ve.isAggregated ? "aggEdge" : "edge";
    state.selectedId = ve.key;
    state.selectedEdgeObj = ve;
    draw();
    renderEdgeInspector(ve);
  }

  function clearSelection() {
    state.selectedType = null;
    state.selectedId = null;
    state.selectedEdgeObj = null;
    rebuildLayout(false);
    renderDefaultInspector();
  }

  function escHtml(str) {
    return String(str ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function renderDefaultInspector() {
    const s = GRAPH.summary;
    inspTitle.textContent = GRAPH.metadata.repositoryName;
    inspSubtitle.textContent = `Schema v${GRAPH.schemaVersion} · Config: ${GRAPH.metadata.configuration}`;

    inspBody.innerHTML = `
      <div class="section-title">Repository Summary</div>
      <div class="kv-grid">
        <div class="kv-key">Projects</div><div class="kv-val"><b>${s.projectCount}</b> (${s.projectsOutsideSolutions} outside solutions)</div>
        <div class="kv-key">Solutions</div><div class="kv-val">${s.solutionCount}</div>
        <div class="kv-key">Submodules</div><div class="kv-val">${s.submoduleCount}</div>
        <div class="kv-key">External NuGet</div><div class="kv-val">${s.externalPackageCount}</div>
        <div class="kv-key">Internal NuGet</div><div class="kv-val">${s.verifiedInternalPackageCount} (${s.duplicatePackageIdCount} duplicate)</div>
        <div class="kv-key">Restore Assets</div><div class="kv-val">${s.projectsWithRestoreMetadata} available, ${s.projectsMissingRestoreMetadata} missing</div>
        <div class="kv-key">Cycles</div><div class="kv-val">${s.cycleCount}</div>
        <div class="kv-key">Diagnostics</div><div class="kv-val">${s.diagnosticCount}</div>
      </div>
      <div class="section-title">Edge Counts</div>
      <div class="kv-grid">
        <div class="kv-key">ProjectReference</div><div class="kv-val">${s.projectReferenceEdges}</div>
        <div class="kv-key">Internal NuGet</div><div class="kv-val">${s.internalPackageReferenceEdges}</div>
        <div class="kv-key">External NuGet</div><div class="kv-val">${s.externalPackageReferenceEdges}</div>
        <div class="kv-key">Transitive Int</div><div class="kv-val">${s.transitiveInternalPackageEdges}</div>
        <div class="kv-key">Transitive Ext</div><div class="kv-val">${s.transitiveExternalPackageEdges}</div>
        <div class="kv-key">Conditional</div><div class="kv-val">${s.conditionalInactiveEdges}</div>
        <div class="kv-key">Unresolved</div><div class="kv-val">${s.unresolvedEdges}</div>
      </div>
      <div class="empty-state">Select any project, package, group, or edge on the canvas to inspect full metadata and verifiable evidence.</div>
    `;
  }

  function renderGroupInspector(g) {
    inspTitle.textContent = g.path || g.name;
    inspSubtitle.textContent = `${g.projectCount} projects${g.isSubmodule ? " · Git Submodule" : " · Directory Group"}`;

    const isExpanded = state.expandedGroups.has(g.id);
    const outAgg = (GRAPH.overviewEdges || []).filter(e => e.sourceGroupId === g.id);
    const inAgg = (GRAPH.overviewEdges || []).filter(e => e.targetGroupId === g.id);

    let html = `
      <div style="margin-bottom:10px;display:flex;gap:6px;">
        <button class="btn primary btn-sm" id="insp-toggle-expand">${isExpanded ? "Collapse Group" : "Expand Group Projects"}</button>
      </div>
      <div class="kv-grid">
        <div class="kv-key">Path</div><div class="kv-val mono">${escHtml(g.path)}</div>
        <div class="kv-key">Submodule</div><div class="kv-val">${g.isSubmodule ? escHtml(g.submoduleName || "Yes") : "No"}</div>
        <div class="kv-key">Projects</div><div class="kv-val">${g.projectCount}</div>
        <div class="kv-key">Outgoing Groups</div><div class="kv-val">${outAgg.length}</div>
        <div class="kv-key">Incoming Groups</div><div class="kv-val">${inAgg.length}</div>
      </div>
      <div class="section-title">Projects in Group (${g.projectIds.length})</div>
      <div class="dep-list">
    `;

    for (const pid of g.projectIds) {
      const p = nodeById.get(pid);
      if (!p) continue;
      html += `<div class="dep-card">
        <div class="dep-card-head">
          <button class="dep-link" data-jump="${escHtml(p.id)}">${escHtml(p.name)}</button>
          <span class="tag">${escHtml(p.projectKind)}</span>
        </div>
        <div class="mono" style="color:var(--text-subtle);margin-top:2px;">${escHtml(p.relativePath || "")}</div>
      </div>`;
    }
    html += `</div>`;
    inspBody.innerHTML = html;

    document.getElementById("insp-toggle-expand")?.addEventListener("click", () => {
      if (state.expandedGroups.has(g.id)) state.expandedGroups.delete(g.id);
      else state.expandedGroups.add(g.id);
      rebuildLayout(false);
      renderGroupInspector(g);
    });
    bindJumpLinks();
  }

  function renderNodeInspector(n) {
    inspTitle.textContent = n.name;
    inspSubtitle.textContent = n.relativePath || n.id;

    const directOut = (outEdgesByNode.get(n.id) || []).filter(e => e.isDirect && e.kind !== "PackageDependency");
    const transitiveOut = (outEdgesByNode.get(n.id) || []).filter(e => !e.isDirect && e.kind !== "PackageDependency");
    const reverseIn = (inEdgesByNode.get(n.id) || []).filter(e => e.kind !== "PackageDependency");

    const tfmsHtml = (n.targetFrameworks || []).length
      ? n.targetFrameworks.map(t => `<span class="tag blue">${escHtml(t)}</span>`).join("")
      : "<span class='empty-state'>none</span>";

    const restoreTag = n.restoreMetadataStatus === "Available"
      ? `<span class="tag green">Available</span>`
      : n.restoreMetadataStatus === "Invalid"
        ? `<span class="tag red">Invalid</span>`
        : `<span class="tag amber">Missing</span>`;

    let html = `
      <div class="kv-grid">
        <div class="kv-key">Node Kind</div><div class="kv-val"><span class="tag blue">${escHtml(n.kind)}</span>${n.projectKind && n.projectKind !== "Unknown" ? `<span class="tag">${escHtml(n.projectKind)}</span>` : ""}</div>
        ${n.language ? `<div class="kv-key">Language</div><div class="kv-val">${escHtml(n.language)}</div>` : ""}
        ${n.submodule ? `<div class="kv-key">Submodule</div><div class="kv-val"><span class="tag purple">${escHtml(n.submodule)}</span></div>` : ""}
        ${n.packageId ? `<div class="kv-key">Package ID</div><div class="kv-val mono">${escHtml(n.packageId)} ${n.isPackable ? `<span class="tag green">Packable</span>` : ""}</div>` : ""}
        ${n.packageVersion ? `<div class="kv-key">Version</div><div class="kv-val mono">${escHtml(n.packageVersion)}</div>` : ""}
        ${n.observedVersions?.length ? `<div class="kv-key">Versions</div><div class="kv-val mono">${escHtml(n.observedVersions.join(", "))}</div>` : ""}
        ${n.kind === "Project" ? `<div class="kv-key">Target Frameworks</div><div class="kv-val">${tfmsHtml}</div>` : ""}
        ${n.kind === "Project" ? `<div class="kv-key">Restore Assets</div><div class="kv-val">${restoreTag} ${n.assetsFilePath ? `<span class="mono">${escHtml(n.assetsFilePath)}</span>` : ""}</div>` : ""}
        ${n.kind === "Project" ? `<div class="kv-key">Evaluation</div><div class="kv-val">${escHtml(n.evaluationMethod)}</div>` : ""}
        ${n.centralPackageManagementFile ? `<div class="kv-key">Central Packages</div><div class="kv-val mono">${escHtml(n.centralPackageManagementFile)}</div>` : ""}
      </div>
    `;

    if (n.solutions && n.solutions.length > 0) {
      html += `<div class="section-title">Solutions (${n.solutions.length})</div><div style="margin-bottom:8px;">` +
        n.solutions.map(s => `<span class="tag mono">${escHtml(s)}</span>`).join("") + `</div>`;
    } else if (n.kind === "Project") {
      html += `<div class="section-title">Solutions</div><div class="tag amber">Not in any discovered solution</div>`;
    }

    if (n.importedBuildFiles && n.importedBuildFiles.length > 0) {
      html += `<div class="section-title">Imported Build Files (${n.importedBuildFiles.length})</div><div style="margin-bottom:8px;">` +
        n.importedBuildFiles.map(f => `<div class="mono" style="font-size:11px;color:var(--text-muted);">${escHtml(f)}</div>`).join("") + `</div>`;
    }

    // Tabs for Direct / Transitive / Reverse dependencies
    html += `
      <div class="sub-tabs">
        <button class="sub-tab ${state.inspectorTab === "direct" ? "active" : ""}" data-itab="direct">Direct (${directOut.length})</button>
        <button class="sub-tab ${state.inspectorTab === "transitive" ? "active" : ""}" data-itab="transitive">Transitive (${transitiveOut.length})</button>
        <button class="sub-tab ${state.inspectorTab === "reverse" ? "active" : ""}" data-itab="reverse">Reverse (${reverseIn.length})</button>
      </div>
      <div id="insp-dep-list" class="dep-list"></div>
    `;

    inspBody.innerHTML = html;

    const renderList = () => {
      const container = document.getElementById("insp-dep-list");
      const list = state.inspectorTab === "direct" ? directOut
        : state.inspectorTab === "transitive" ? transitiveOut
        : reverseIn;
      const isRev = state.inspectorTab === "reverse";

      if (list.length === 0) {
        container.innerHTML = `<div class="empty-state">No dependencies in this category.</div>`;
        return;
      }

      container.innerHTML = list.slice(0, 150).map(e => {
        const otherId = isRev ? e.sourceId : e.targetId;
        const other = nodeById.get(otherId);
        const name = other ? other.name : otherId;
        const ver = e.resolvedVersion || e.declaredVersion || "";
        const statusClass = e.resolutionStatus === "Resolved" ? "green"
          : e.resolutionStatus === "Unresolved" ? "red"
          : e.resolutionStatus === "ConditionalInactive" ? "teal" : "amber";
        const evidenceHtml = (e.evidence || []).map(ev =>
          `<div class="evidence-item"><b>${escHtml(ev.source)}</b>${ev.filePath ? ` · <span class="mono">${escHtml(ev.filePath)}${ev.lineNumber ? ":" + ev.lineNumber : ""}</span>` : ""}${ev.detail ? `<div>${escHtml(ev.detail)}</div>` : ""}</div>`
        ).join("");

        return `<div class="dep-card">
          <div class="dep-card-head">
            <button class="dep-link" data-jump="${escHtml(otherId)}">${escHtml(name)}</button>
            <span class="tag ${statusClass}">${escHtml(e.resolutionStatus)}</span>
          </div>
          <div style="margin-top:4px;">
            <span class="tag purple">${escHtml(e.kind)}</span>
            ${ver ? `<span class="tag mono">${escHtml(ver)}</span>` : ""}
            ${e.condition ? `<span class="tag teal mono">Cond: ${escHtml(truncate(e.condition, 40))}</span>` : ""}
          </div>
          ${evidenceHtml ? `<div class="evidence-box">${evidenceHtml}</div>` : ""}
        </div>`;
      }).join("") + (list.length > 150 ? `<div class="empty-state">Showing first 150 of ${list.length} dependencies.</div>` : "");

      bindJumpLinks();
    };

    inspBody.querySelectorAll(".sub-tab").forEach(btn => {
      btn.addEventListener("click", () => {
        state.inspectorTab = btn.dataset.itab;
        inspBody.querySelectorAll(".sub-tab").forEach(b => b.classList.toggle("active", b.dataset.itab === state.inspectorTab));
        renderList();
      });
    });

    renderList();
  }

  function renderEdgeInspector(ve) {
    const srcLabel = state.layout.itemById.get(ve.sourceId)?.label || ve.sourceId;
    const dstLabel = state.layout.itemById.get(ve.targetId)?.label || ve.targetId;
    inspTitle.textContent = ve.isAggregated
      ? `Aggregated Link (${ve.rawEdges.length} dependencies)`
      : `Dependency Evidence`;
    inspSubtitle.textContent = `${srcLabel} → ${dstLabel}`;

    const html = ve.rawEdges.slice(0, 120).map(e => {
      const sn = nodeById.get(e.sourceId)?.name || e.sourceId;
      const tn = nodeById.get(e.targetId)?.name || e.targetId;
      const statusClass = e.resolutionStatus === "Resolved" ? "green"
        : e.resolutionStatus === "Unresolved" ? "red"
        : e.resolutionStatus === "ConditionalInactive" ? "teal" : "amber";
      const evHtml = (e.evidence || []).map(ev =>
        `<div class="evidence-item"><b>${escHtml(ev.source)}</b>${ev.filePath ? ` · <span class="mono">${escHtml(ev.filePath)}${ev.lineNumber ? ":" + ev.lineNumber : ""}</span>` : ""}${ev.targetFramework ? ` <span class="tag blue">${escHtml(ev.targetFramework)}</span>` : ""}${ev.detail ? `<div>${escHtml(ev.detail)}</div>` : ""}</div>`
      ).join("");

      return `<div class="dep-card">
        <div class="dep-card-head">
          <span><button class="dep-link" data-jump="${escHtml(e.sourceId)}">${escHtml(sn)}</button> → <button class="dep-link" data-jump="${escHtml(e.targetId)}">${escHtml(tn)}</button></span>
          <span class="tag ${statusClass}">${escHtml(e.resolutionStatus)}</span>
        </div>
        <div style="margin-top:4px;">
          <span class="tag purple">${escHtml(e.kind)}</span>
          ${e.packageId ? `<span class="tag mono">pkg: ${escHtml(e.packageId)}</span>` : ""}
          ${e.declaredVersion ? `<span class="tag mono">decl: ${escHtml(e.declaredVersion)}</span>` : ""}
          ${e.resolvedVersion ? `<span class="tag green mono">res: ${escHtml(e.resolvedVersion)}</span>` : ""}
        </div>
        ${e.versionSource ? `<div style="font-size:11px;color:var(--text-subtle);margin-top:3px;">Version source: <span class="mono">${escHtml(e.versionSource)}</span></div>` : ""}
        ${e.condition ? `<div style="font-size:11px;color:var(--teal);margin-top:3px;">Condition: <span class="mono">${escHtml(e.condition)}</span></div>` : ""}
        ${e.viaNodeIds?.length ? `<div style="font-size:11px;color:var(--text-subtle);margin-top:3px;">Via: <span class="mono">${escHtml(e.viaNodeIds.map(id => nodeById.get(id)?.name || id).join(", "))}</span></div>` : ""}
        ${evHtml ? `<div class="evidence-box">${evHtml}</div>` : ""}
      </div>`;
    }).join("") + (ve.rawEdges.length > 120 ? `<div class="empty-state">Showing first 120 of ${ve.rawEdges.length} edges.</div>` : "");

    inspBody.innerHTML = `<div class="dep-list">${html}</div>`;
    bindJumpLinks();
  }

  function bindJumpLinks() {
    inspBody.querySelectorAll("[data-jump]").forEach(btn => {
      btn.addEventListener("click", () => selectNodeById(btn.dataset.jump, true));
    });
  }

  // Sidebar Lists
  function renderGroupsSidebar(filterText) {
    const q = (filterText || "").trim().toLowerCase();
    const list = depth1Groups.filter(g => !q || g.path.toLowerCase().includes(q));
    groupsListEl.innerHTML = list.map(g => {
      const exp = state.expandedGroups.has(g.id);
      return `<div class="group-row" data-gid="${escHtml(g.id)}">
        <label class="check-left" style="cursor:pointer;">
          <input type="checkbox" class="grp-toggle" data-gid="${escHtml(g.id)}" ${exp ? "checked" : ""} />
          <span>${escHtml(g.path)}</span>
        </label>
        <span class="count-pill">${g.projectCount}</span>
      </div>`;
    }).join("");

    groupsListEl.querySelectorAll(".grp-toggle").forEach(cb => {
      cb.addEventListener("change", (ev) => {
        ev.stopPropagation();
        const gid = cb.dataset.gid;
        if (cb.checked) state.expandedGroups.add(gid);
        else state.expandedGroups.delete(gid);
        rebuildLayout(false);
      });
    });

    groupsListEl.querySelectorAll(".group-row").forEach(row => {
      row.addEventListener("click", (ev) => {
        if (ev.target.tagName === "INPUT") return;
        selectGroupById(row.dataset.gid);
        focusItem(row.dataset.gid);
      });
    });
  }

  function renderDiagnosticsSidebar(codeFilter) {
    const diags = (GRAPH.diagnostics || []).filter(d => !codeFilter || d.code === codeFilter);
    if (diags.length === 0) {
      diagListEl.innerHTML = `<div class="empty-state">No diagnostics match the filter.</div>`;
      return;
    }
    diagListEl.innerHTML = diags.slice(0, 200).map((d, idx) => {
      const cls = d.severity === "Error" ? "error" : d.severity === "Info" ? "info" : "";
      return `<div class="diag-card ${cls}" data-didx="${idx}" data-pid="${escHtml(d.projectId || "")}">
        <div style="font-weight:700;font-size:11.5px;">${escHtml(d.code)} <span class="tag">${escHtml(d.severity)}</span></div>
        <div style="font-size:11.5px;margin-top:3px;">${escHtml(d.message)}</div>
        ${d.filePath ? `<div class="mono" style="font-size:10.5px;color:var(--text-subtle);margin-top:2px;">${escHtml(d.filePath)}</div>` : ""}
      </div>`;
    }).join("") + (diags.length > 200 ? `<div class="empty-state">Showing first 200 of ${diags.length} diagnostics.</div>` : "");

    diagListEl.querySelectorAll(".diag-card").forEach(card => {
      card.addEventListener("click", () => {
        const pid = card.dataset.pid;
        if (pid && nodeById.has(pid)) selectNodeById(pid, true);
      });
    });
  }

  // Export Functions (SVG, PNG, DOT, JSON — 100% client-side)
  function downloadFile(filename, content, mimeType) {
    const blob = new Blob([content], { type: mimeType });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  function exportCurrentSvg() {
    const b = state.layout.bounds;
    const pad = 40;
    const w = Math.ceil(b.maxX - b.minX + pad * 2);
    const h = Math.ceil(b.maxY - b.minY + pad * 2);
    const ox = -b.minX + pad;
    const oy = -b.minY + pad;

    const lines = [];
    lines.push(`<?xml version="1.0" encoding="UTF-8"?>`);
    lines.push(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}" style="background:#ffffff;font-family:-apple-system,Segoe UI,sans-serif;">`);
    lines.push(`<rect width="100%" height="100%" fill="#ffffff"/>`);
    lines.push(`<g transform="translate(${ox.toFixed(1)},${oy.toFixed(1)})">`);

    for (const f of state.layout.frames) {
      lines.push(`<rect x="${f.x.toFixed(1)}" y="${f.y.toFixed(1)}" width="${f.w.toFixed(1)}" height="${f.h.toFixed(1)}" rx="10" fill="#f1f5f9" stroke="#cbd5e1" stroke-width="1.4"/>`);
      lines.push(`<text x="${(f.x + 12).toFixed(1)}" y="${(f.y + 21).toFixed(1)}" font-size="12" font-weight="700" fill="#1e293b">${escHtml(f.label)}</text>`);
    }

    for (const ve of state.layout.edges) {
      const g = edgeCurvePoints(ve);
      if (!g) continue;
      const st = getVisualEdgeStyle(ve);
      const d = g.kind === "cubic"
        ? `M ${g.x1.toFixed(1)} ${g.y1.toFixed(1)} C ${g.cx1.toFixed(1)} ${g.cy1.toFixed(1)}, ${g.cx2.toFixed(1)} ${g.cy2.toFixed(1)}, ${g.x2.toFixed(1)} ${g.y2.toFixed(1)}`
        : `M ${g.x1.toFixed(1)} ${g.y1.toFixed(1)} Q ${g.cx.toFixed(1)} ${g.cy.toFixed(1)}, ${g.x2.toFixed(1)} ${g.y2.toFixed(1)}`;
      const dash = st.dash.length ? ` stroke-dasharray="${st.dash.join(",")}"` : "";
      lines.push(`<path d="${d}" fill="none" stroke="${st.color}" stroke-width="${st.width.toFixed(2)}" stroke-opacity="0.72"${dash}/>`);
      if (ve.isAggregated) {
        lines.push(`<text x="${g.midX.toFixed(1)}" y="${(g.midY + 3).toFixed(1)}" text-anchor="middle" font-size="9.5" font-weight="700" fill="${st.color}">${ve.rawEdges.length}</text>`);
      }
    }

    for (const item of state.layout.items) {
      const fill = item.type === "group" ? (item.isSubmodule ? "#eef2ff" : "#ecfdf5") : "#eff6ff";
      const border = item.type === "group" ? (item.isSubmodule ? "#4f46e5" : "#059669") : "#3b82f6";
      lines.push(`<rect x="${item.x.toFixed(1)}" y="${item.y.toFixed(1)}" width="${item.w.toFixed(1)}" height="${item.h.toFixed(1)}" rx="8" fill="${fill}" stroke="${border}" stroke-width="1.4"/>`);
      lines.push(`<text x="${(item.x + 12).toFixed(1)}" y="${(item.y + (item.type === "group" ? 26 : 16)).toFixed(1)}" font-size="${item.type === "group" ? 12 : 11}" font-weight="600" fill="#0f172a">${escHtml(truncate(item.label, 26))}</text>`);
      lines.push(`<text x="${(item.x + 12).toFixed(1)}" y="${(item.y + (item.type === "group" ? 44 : 30)).toFixed(1)}" font-size="9.5" fill="#475569">${escHtml(truncate(item.sublabel || "", 28))}</text>`);
    }

    lines.push(`</g></svg>`);
    downloadFile(`${GRAPH.metadata.repositoryName}-view.svg`, lines.join("\n"), "image/svg+xml;charset=utf-8");
  }

  function exportCurrentPng() {
    const a = document.createElement("a");
    a.href = canvas.toDataURL("image/png");
    a.download = `${GRAPH.metadata.repositoryName}-view.png`;
    document.body.appendChild(a);
    a.click();
    a.remove();
  }

  function exportFilteredDot() {
    const sanitize = (s) => "n_" + s.replace(/[^a-zA-Z0-9_]/g, "_");
    const escDot = (s) => String(s).replace(/\\/g, "\\\\").replace(/"/g, '\\"');
    const lines = ["digraph FilteredDependencies {", "  rankdir=LR;", "  node [shape=box, style=\"rounded,filled\"];"];
    for (const item of state.layout.items) {
      lines.push(`  ${sanitize(item.id)} [label="${escDot(item.label)}"];`);
    }
    for (const ve of state.layout.edges) {
      const st = getVisualEdgeStyle(ve);
      const lbl = ve.isAggregated ? ` label="${ve.rawEdges.length}",` : "";
      lines.push(`  ${sanitize(ve.sourceId)} -> ${sanitize(ve.targetId)} [${lbl} color="${st.color}"];`);
    }
    lines.push("}");
    downloadFile(`${GRAPH.metadata.repositoryName}-filtered.dot`, lines.join("\n"), "text/vnd.graphviz;charset=utf-8");
  }

  function exportFilteredJson() {
    const payload = {
      repository: GRAPH.metadata.repositoryName,
      visibleItems: state.layout.items.map(i => ({ id: i.id, type: i.type, label: i.label })),
      visibleEdges: state.layout.edges.map(ve => ({
        sourceId: ve.sourceId,
        targetId: ve.targetId,
        isAggregated: ve.isAggregated,
        count: ve.rawEdges.length,
        edges: ve.rawEdges
      }))
    };
    downloadFile(`${GRAPH.metadata.repositoryName}-filtered.json`, JSON.stringify(payload, null, 2), "application/json;charset=utf-8");
  }

  // Event Wiring
  function updateExternalButton() {
    btnExternal.textContent = `External NuGet: ${state.showExternal ? "On" : "Off"}`;
    btnExternal.classList.toggle("active", state.showExternal);
  }

  // Canvas pointer events
  let isDragging = false;
  let dragMoved = false;
  let dragStartX = 0;
  let dragStartY = 0;
  let camStartX = 0;
  let camStartY = 0;

  canvas.addEventListener("mousedown", (ev) => {
    if (ev.button !== 0) return;
    isDragging = true;
    dragMoved = false;
    dragStartX = ev.clientX;
    dragStartY = ev.clientY;
    camStartX = state.camera.x;
    camStartY = state.camera.y;
    canvas.classList.add("dragging");
  });

  window.addEventListener("mousemove", (ev) => {
    if (isDragging) {
      const dx = ev.clientX - dragStartX;
      const dy = ev.clientY - dragStartY;
      if (Math.hypot(dx, dy) > 3) dragMoved = true;
      state.camera.x = camStartX + dx;
      state.camera.y = camStartY + dy;
      draw();
      return;
    }

    if (ev.target === canvas) {
      const w = screenToWorld(ev.clientX, ev.clientY);
      const hit = hitTest(w.x, w.y);
      canvas.classList.toggle("pointer", !!hit);
    }
  });

  window.addEventListener("mouseup", (ev) => {
    if (!isDragging) return;
    isDragging = false;
    canvas.classList.remove("dragging");

    if (!dragMoved && ev.target === canvas) {
      const w = screenToWorld(ev.clientX, ev.clientY);
      const hit = hitTest(w.x, w.y);
      if (!hit) {
        clearSelection();
      } else if (hit.kind === "expandBtn") {
        state.expandedGroups.add(hit.item.id);
        rebuildLayout(false);
      } else if (hit.kind === "collapseBtn") {
        state.expandedGroups.delete(hit.frame.id);
        rebuildLayout(false);
      } else if (hit.kind === "item") {
        if (hit.item.type === "group") selectGroupById(hit.item.id);
        else selectNodeById(hit.item.id, false);
      } else if (hit.kind === "frame") {
        selectGroupById(hit.frame.id);
      } else if (hit.kind === "edge") {
        selectVisualEdge(hit.edge);
      }
    }
  });

  canvas.addEventListener("dblclick", (ev) => {
    const w = screenToWorld(ev.clientX, ev.clientY);
    const hit = hitTest(w.x, w.y);
    if (hit && hit.kind === "item" && hit.item.type === "group") {
      state.expandedGroups.add(hit.item.id);
      rebuildLayout(false);
    } else if (hit && hit.kind === "frame") {
      state.expandedGroups.delete(hit.frame.id);
      rebuildLayout(false);
    }
  });

  canvas.addEventListener("wheel", (ev) => {
    ev.preventDefault();
    const factor = ev.deltaY < 0 ? 1.14 : 0.88;
    zoomBy(factor, ev.clientX, ev.clientY);
  }, { passive: false });

  // Toolbar controls
  document.getElementById("btn-toggle-sidebar").addEventListener("click", () => {
    document.getElementById("sidebar").classList.toggle("collapsed");
    resizeCanvas();
  });

  document.getElementById("btn-close-insp").addEventListener("click", clearSelection);
  document.getElementById("btn-zoom-in").addEventListener("click", () => zoomBy(1.25));
  document.getElementById("btn-zoom-out").addEventListener("click", () => zoomBy(0.8));
  document.getElementById("btn-fit").addEventListener("click", fitToScreen);

  btnExternal.addEventListener("click", () => {
    state.showExternal = !state.showExternal;
    updateExternalButton();
    rebuildLayout(false);
  });

  document.getElementById("btn-expand-all").addEventListener("click", () => {
    for (const g of depth1Groups) state.expandedGroups.add(g.id);
    rebuildLayout(true);
  });

  document.getElementById("btn-collapse-all").addEventListener("click", () => {
    state.expandedGroups.clear();
    rebuildLayout(true);
  });

  document.getElementById("btn-reset").addEventListener("click", () => {
    state.expandedGroups.clear();
    if (GRAPH.summary.projectCount <= 28) {
      for (const g of depth1Groups) state.expandedGroups.add(g.id);
    }
    state.showExternal = false;
    state.includeTests = true;
    state.tfmFilter = "";
    state.solutionFilter = "";
    state.showConditional = true;
    state.showUnresolved = true;
    state.hlDirect = true;
    state.hlTransitive = true;
    state.hlReverse = true;
    state.hlIsolate = false;
    state.selectedType = null;
    state.selectedId = null;
    state.selectedEdgeObj = null;
    state.enabledKinds = new Set(["ProjectReference", "InternalPackageReference", "ExternalPackageReference", "ProducesPackage"]);

    tfmSelect.value = "";
    slnSelect.value = "";
    searchInput.value = "";
    document.getElementById("chk-tests").checked = true;
    document.getElementById("chk-conditional").checked = true;
    document.getElementById("chk-unresolved").checked = true;
    document.getElementById("hl-direct").checked = true;
    document.getElementById("hl-transitive").checked = true;
    document.getElementById("hl-reverse").checked = true;
    document.getElementById("hl-isolate").checked = false;
    document.querySelectorAll(".edge-filter").forEach(cb => {
      cb.checked = state.enabledKinds.has(cb.value);
    });
    updateExternalButton();
    renderDefaultInspector();
    rebuildLayout(true);
  });

  // Export dropdown
  const exportMenu = document.getElementById("export-menu");
  document.getElementById("btn-export").addEventListener("click", (ev) => {
    ev.stopPropagation();
    exportMenu.classList.toggle("open");
  });
  document.addEventListener("click", () => exportMenu.classList.remove("open"));
  document.getElementById("exp-svg").addEventListener("click", exportCurrentSvg);
  document.getElementById("exp-png").addEventListener("click", exportCurrentPng);
  document.getElementById("exp-dot").addEventListener("click", exportFilteredDot);
  document.getElementById("exp-json").addEventListener("click", exportFilteredJson);

  // Filters & Tabs
  document.querySelectorAll(".tab-btn").forEach(btn => {
    btn.addEventListener("click", () => {
      document.querySelectorAll(".tab-btn").forEach(b => b.classList.remove("active"));
      document.querySelectorAll(".tab-panel").forEach(p => p.classList.remove("active"));
      btn.classList.add("active");
      document.getElementById("tab-" + btn.dataset.tab).classList.add("active");
    });
  });

  tfmSelect.addEventListener("change", () => { state.tfmFilter = tfmSelect.value; rebuildLayout(true); });
  slnSelect.addEventListener("change", () => { state.solutionFilter = slnSelect.value; rebuildLayout(true); });
  document.getElementById("chk-tests").addEventListener("change", (ev) => { state.includeTests = ev.target.checked; rebuildLayout(false); });
  document.getElementById("chk-conditional").addEventListener("change", (ev) => { state.showConditional = ev.target.checked; rebuildLayout(false); });
  document.getElementById("chk-unresolved").addEventListener("change", (ev) => { state.showUnresolved = ev.target.checked; rebuildLayout(false); });
  document.getElementById("hl-direct").addEventListener("change", (ev) => { state.hlDirect = ev.target.checked; rebuildLayout(false); });
  document.getElementById("hl-transitive").addEventListener("change", (ev) => { state.hlTransitive = ev.target.checked; rebuildLayout(false); });
  document.getElementById("hl-reverse").addEventListener("change", (ev) => { state.hlReverse = ev.target.checked; rebuildLayout(false); });
  document.getElementById("hl-isolate").addEventListener("change", (ev) => { state.hlIsolate = ev.target.checked; rebuildLayout(true); });

  document.querySelectorAll(".edge-filter").forEach(cb => {
    cb.addEventListener("change", () => {
      if (cb.checked) state.enabledKinds.add(cb.value);
      else state.enabledKinds.delete(cb.value);
      rebuildLayout(false);
    });
  });

  document.getElementById("group-filter-input").addEventListener("input", (ev) => renderGroupsSidebar(ev.target.value));
  diagCodeSelect.addEventListener("change", (ev) => renderDiagnosticsSidebar(ev.target.value));

  // Search
  searchInput.addEventListener("input", () => {
    const q = searchInput.value.trim().toLowerCase();
    if (!q) {
      searchResults.classList.remove("open");
      return;
    }

    const hits = [];
    for (const n of GRAPH.nodes) {
      const hay = `${n.name} ${n.packageId || ""} ${n.relativePath || ""} ${n.submodule || ""}`.toLowerCase();
      if (hay.includes(q)) {
        hits.push(n);
        if (hits.length >= 40) break;
      }
    }

    if (hits.length === 0) {
      searchResults.innerHTML = `<div class="search-item"><span class="empty-state" style="padding:0">No matching projects or packages</span></div>`;
    } else {
      searchResults.innerHTML = hits.map(n => `
        <div class="search-item" data-nid="${escHtml(n.id)}">
          <div class="search-item-title">
            <span>${escHtml(n.name)}</span>
            <span class="tag">${escHtml(n.kind)}</span>
          </div>
          <div class="search-item-sub">${escHtml(n.relativePath || n.packageId || n.id)}</div>
        </div>
      `).join("");

      searchResults.querySelectorAll(".search-item[data-nid]").forEach(item => {
        item.addEventListener("click", () => {
          searchResults.classList.remove("open");
          selectNodeById(item.dataset.nid, true);
        });
      });
    }
    searchResults.classList.add("open");
  });

  document.addEventListener("click", (ev) => {
    if (!ev.target.closest(".search-wrap")) searchResults.classList.remove("open");
  });

  window.addEventListener("resize", resizeCanvas);

  // Boot
  initUi();
  updateExternalButton();
  resizeCanvas();
  rebuildLayout(true);
})();

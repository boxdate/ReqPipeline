window.reqPipelineV2 = {
    downloadTextFile: function (fileName, content, mimeType) {
        const blob = new Blob([content], { type: mimeType || "application/json;charset=utf-8" });
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement("a");
        anchor.href = url;
        anchor.download = fileName;
        document.body.appendChild(anchor);
        anchor.click();
        document.body.removeChild(anchor);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    downloadBase64File: function (fileName, base64, mimeType) {
        const binaryString = atob(base64);
        const bytes = new Uint8Array(binaryString.length);
        for (let i = 0; i < binaryString.length; i++) {
            bytes[i] = binaryString.charCodeAt(i);
        }
        const blob = new Blob([bytes], { type: mimeType || "application/octet-stream" });
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement("a");
        anchor.href = url;
        anchor.download = fileName;
        document.body.appendChild(anchor);
        anchor.click();
        document.body.removeChild(anchor);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    downloadSvgFromElement: function (elementId, fileName) {
        const container = document.getElementById(elementId);
        if (!container) {
            return false;
        }
        const svg = container.querySelector("svg");
        if (!svg) {
            return false;
        }
        const serializer = new XMLSerializer();
        let svgText = serializer.serializeToString(svg);
        if (!svgText.includes('xmlns="http://www.w3.org/2000/svg"')) {
            svgText = svgText.replace("<svg", '<svg xmlns="http://www.w3.org/2000/svg"');
        }
        this.downloadTextFile(fileName, svgText, "image/svg+xml;charset=utf-8");
        return true;
    },
    copyToClipboard: async function (text) {
        if (navigator.clipboard && navigator.clipboard.writeText) {
            await navigator.clipboard.writeText(text);
            return true;
        }
        const textarea = document.createElement("textarea");
        textarea.value = text;
        textarea.style.position = "fixed";
        textarea.style.opacity = "0";
        document.body.appendChild(textarea);
        textarea.select();
        const ok = document.execCommand("copy");
        document.body.removeChild(textarea);
        return ok;
    },
    _draftStorageKey: "reqpipeline.v2.draft",
    saveDraft: function (json) {
        try {
            window.localStorage.setItem(this._draftStorageKey, json);
            return true;
        } catch (err) {
            return false;
        }
    },
    loadDraft: function () {
        try {
            return window.localStorage.getItem(this._draftStorageKey);
        } catch (err) {
            return null;
        }
    },
    clearDraft: function () {
        try {
            window.localStorage.removeItem(this._draftStorageKey);
            return true;
        } catch (err) {
            return false;
        }
    },
    _mermaidInitialized: false,
    _mermaidRenderSeq: 0,
    renderMermaid: async function (elementId, code) {
        const container = document.getElementById(elementId);
        if (!container) {
            return false;
        }
        if (typeof window.mermaid === "undefined") {
            container.textContent = "Mermaid.js failed to load (you may be offline).";
            return false;
        }
        try {
            if (!this._mermaidInitialized) {
                window.mermaid.initialize({
                    startOnLoad: false,
                    securityLevel: "strict",
                    theme: "base",
                    themeVariables: {
                        background: "#FAF9F6",
                        primaryColor: "#FFFFFF",
                        primaryTextColor: "#1C1917",
                        primaryBorderColor: "#2563EB",
                        secondaryColor: "#F3F1EC",
                        secondaryTextColor: "#1C1917",
                        secondaryBorderColor: "#D6D3CD",
                        tertiaryColor: "#EFF6FF",
                        tertiaryTextColor: "#1D4ED8",
                        tertiaryBorderColor: "#BFDBFE",
                        lineColor: "#57534E",
                        textColor: "#1C1917",
                        edgeLabelBackground: "#FAF9F6",
                        labelBackgroundColor: "#FAF9F6",
                        transitionColor: "#57534E",
                        transitionLabelColor: "#1C1917",
                        stateBkg: "#FFFFFF",
                        stateLabelColor: "#1C1917",
                        compositeBackground: "#F3F1EC",
                        specialStateColor: "#1D4ED8",
                        fontFamily: '-apple-system, BlinkMacSystemFont, "Segoe UI", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", Meiryo, sans-serif',
                        fontSize: "13px"
                    }
                });
                this._mermaidInitialized = true;
            }
            this._mermaidRenderSeq += 1;
            const renderId = "mermaid-svg-" + this._mermaidRenderSeq;
            const result = await window.mermaid.render(renderId, code);
            container.innerHTML = result.svg;
            return true;
        } catch (err) {
            container.textContent = "Mermaid render error: " + (err && err.message ? err.message : String(err));
            return false;
        }
    }
};

window.reqPipelineGraph = {
    _instances: new Map(),
    _dagreRegistered: false,

    _ensureReady: function () {
        if (typeof window.cytoscape !== "function") {
            return {
                ok: false,
                error: "Failed to load the graph rendering library (Cytoscape.js). Please check your network connection."
            };
        }
        if (typeof window.dagre === "undefined" || typeof window.cytoscapeDagre !== "function") {
            return {
                ok: false,
                error: "Failed to load the graph layout library (dagre). Please check your network connection."
            };
        }
        if (!this._dagreRegistered) {
            try {
                window.cytoscape.use(window.cytoscapeDagre);
                this._dagreRegistered = true;
            } catch (err) {
                return {
                    ok: false,
                    error: "Failed to initialize graph layout: " + (err && err.message ? err.message : String(err))
                };
            }
        }
        return { ok: true, error: null };
    },

    _buildStyle: function () {
        return [
            {
                selector: "node",
                style: {
                    "label": "data(label)",
                    "text-wrap": "wrap",
                    "text-max-width": "132px",
                    "text-valign": "center",
                    "text-halign": "center",
                    "font-family": '-apple-system, BlinkMacSystemFont, "Segoe UI", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", Meiryo, sans-serif',
                    "font-size": "11px",
                    "font-weight": "600",
                    "line-height": "1.28",
                    "color": "#1C1917",
                    "background-color": "#FFFFFF",
                    "border-color": "#A8A29E",
                    "border-width": 1.5,
                    "width": "144px",
                    "height": "54px",
                    "padding": "8px",
                    "transition-property": "opacity, border-color, border-width, background-color",
                    "transition-duration": "0.14s"
                }
            },
            {
                selector: 'node[kind = "Rationale"]',
                style: {
                    "shape": "round-rectangle",
                    "background-color": "#F3F1EC",
                    "border-color": "#78716C",
                    "border-width": 1.5,
                    "width": "152px",
                    "height": "56px"
                }
            },
            {
                selector: 'node[kind = "Composite"]',
                style: {
                    "shape": "rectangle",
                    "background-color": "#FFFFFF",
                    "border-color": "#44403C",
                    "border-width": 2,
                    "width": "156px",
                    "height": "56px"
                }
            },
            {
                selector: 'node[kind = "Atomic"]',
                style: {
                    "shape": "rectangle",
                    "background-color": "#FFFFFF",
                    "border-color": "#A8A29E",
                    "border-width": 1,
                    "width": "146px",
                    "height": "48px",
                    "font-size": "10.5px"
                }
            },
            {
                selector: 'node[kind = "Prohibit"]',
                style: {
                    "shape": "rectangle",
                    "background-color": "#FEF2F2",
                    "border-color": "#DC2626",
                    "border-width": 2,
                    "color": "#991B1B",
                    "width": "146px",
                    "height": "48px",
                    "font-size": "10.5px"
                }
            },
            {
                selector: 'node[kind = "AC"]',
                style: {
                    "shape": "hexagon",
                    "background-color": "#F0FDFA",
                    "border-color": "#0D9488",
                    "border-width": 2,
                    "color": "#0F766E",
                    "width": "164px",
                    "height": "66px",
                    "font-weight": "700"
                }
            },
            {
                selector: 'node[kind = "Glossary"]',
                style: {
                    "shape": "diamond",
                    "background-color": "#FFFBEB",
                    "border-color": "#D97706",
                    "border-width": 1.5,
                    "color": "#92400E",
                    "width": "116px",
                    "height": "72px",
                    "font-size": "10.5px",
                    "text-max-width": "86px"
                }
            },
            {
                selector: 'node[kind = "Journey"]',
                style: {
                    "shape": "octagon",
                    "background-color": "#EFF6FF",
                    "border-color": "#2563EB",
                    "border-width": 1.5,
                    "color": "#1D4ED8",
                    "width": "152px",
                    "height": "60px"
                }
            },
            {
                selector: 'node[kind = "TestSummary"]',
                style: {
                    "shape": "round-tag",
                    "background-color": "#F0FDFA",
                    "border-color": "#0F766E",
                    "border-width": 1,
                    "border-style": "dashed",
                    "color": "#0F766E",
                    "width": "132px",
                    "height": "44px",
                    "font-size": "10.5px"
                }
            },
            {
                selector: "edge",
                style: {
                    "curve-style": "bezier",
                    "width": 1.4,
                    "line-color": "#A8A29E",
                    "target-arrow-shape": "triangle",
                    "target-arrow-color": "#A8A29E",
                    "arrow-scale": 0.85,
                    "transition-property": "opacity, line-color, width",
                    "transition-duration": "0.14s"
                }
            },
            {
                selector: 'edge[relation = "UsesTerm"]',
                style: {
                    "line-style": "dashed",
                    "line-dash-pattern": [4, 4],
                    "width": 1.1,
                    "line-color": "#C7C2B8",
                    "target-arrow-color": "#C7C2B8",
                    "arrow-scale": 0.7
                }
            },
            {
                selector: 'edge[relation = "Verify"]',
                style: {
                    "width": 2,
                    "line-color": "#0D9488",
                    "target-arrow-color": "#0D9488"
                }
            },
            {
                selector: 'edge[relation = "Test"]',
                style: {
                    "width": 1.8,
                    "line-color": "#2563EB",
                    "target-arrow-color": "#2563EB"
                }
            },
            {
                selector: 'edge[relation = "LateralImpact"]',
                style: {
                    "curve-style": "unbundled-bezier",
                    "control-point-distances": [56],
                    "control-point-weights": [0.5],
                    "line-style": "dashed",
                    "line-dash-pattern": [6, 4],
                    "width": 2.2,
                    "line-color": "#D97706",
                    "source-arrow-shape": "triangle",
                    "source-arrow-color": "#D97706",
                    "target-arrow-shape": "triangle",
                    "target-arrow-color": "#D97706",
                    "label": "data(label)",
                    "font-size": "10px",
                    "font-weight": "600",
                    "color": "#92400E",
                    "text-background-color": "#FFFBEB",
                    "text-background-opacity": 0.92,
                    "text-background-padding": "3px",
                    "text-border-color": "#FDE68A",
                    "text-border-width": 1,
                    "text-border-opacity": 0.9,
                    "text-rotation": "none"
                }
            },
            /* 3-Direction Highlight Classes */
            {
                selector: ".dimmed",
                style: {
                    "opacity": 0.15
                }
            },
            {
                selector: "node.hl-upstream",
                style: {
                    "opacity": 1,
                    "border-color": "#2563EB",
                    "border-width": 2.5
                }
            },
            {
                selector: "edge.hl-upstream",
                style: {
                    "opacity": 1,
                    "line-color": "#2563EB",
                    "target-arrow-color": "#2563EB",
                    "width": 2.5
                }
            },
            {
                selector: "node.hl-downstream",
                style: {
                    "opacity": 1,
                    "border-color": "#0D9488",
                    "border-width": 2.5
                }
            },
            {
                selector: "edge.hl-downstream",
                style: {
                    "opacity": 1,
                    "line-color": "#0D9488",
                    "target-arrow-color": "#0D9488",
                    "width": 2.5
                }
            },
            {
                selector: "node.hl-lateral",
                style: {
                    "opacity": 1,
                    "border-color": "#D97706",
                    "border-width": 3,
                    "background-color": "#FFFBEB"
                }
            },
            {
                selector: "edge.hl-lateral",
                style: {
                    "opacity": 1,
                    "line-color": "#D97706",
                    "source-arrow-color": "#D97706",
                    "target-arrow-color": "#D97706",
                    "width": 3
                }
            },
            {
                selector: "node.selected-node",
                style: {
                    "opacity": 1,
                    "border-width": 3.5,
                    "border-color": "#1C1917",
                    "underlay-color": "#1D4ED8",
                    "underlay-padding": "5px",
                    "underlay-opacity": 0.18
                }
            }
        ];
    },

    _applyHighlight: function (cy, nodeId) {
        cy.batch(() => {
            cy.elements().removeClass("selected-node dimmed hl-upstream hl-downstream hl-lateral");

            if (!nodeId) {
                return;
            }

            const target = cy.getElementById(nodeId);
            if (!target || target.empty()) {
                return;
            }

            cy.elements().addClass("dimmed");
            target.removeClass("dimmed").addClass("selected-node");

            const upstreamNodes = cy.collection();
            const upstreamEdges = cy.collection();
            const downstreamNodes = cy.collection();
            const downstreamEdges = cy.collection();
            const lateralNodes = cy.collection();
            const lateralEdges = cy.collection();

            const kind = target.data("kind");

            if (kind === "Glossary") {
                // Glossary special case: UsesTerm (in) -> Atomic/Composite -> Derive (up) -> Composite -> Verify -> AC -> Test -> Journey/TestSummary
                const reqQueue = [];
                const visitedDown = new Set([nodeId]);

                target.incomers('edge[relation = "UsesTerm"]').forEach(edge => {
                    downstreamEdges.merge(edge);
                    const src = edge.source();
                    if (!visitedDown.has(src.id())) {
                        visitedDown.add(src.id());
                        downstreamNodes.merge(src);
                        reqQueue.push(src);
                    }
                });

                // Walk up Derive edges to parent Composite(s)
                const compositeNodes = [];
                while (reqQueue.length > 0) {
                    const curr = reqQueue.shift();
                    if (curr.data("kind") === "Composite") {
                        compositeNodes.push(curr);
                    }
                    curr.incomers('edge[relation = "Derive"]').forEach(edge => {
                        downstreamEdges.merge(edge);
                        const parent = edge.source();
                        if (!visitedDown.has(parent.id())) {
                            visitedDown.add(parent.id());
                            downstreamNodes.merge(parent);
                            reqQueue.push(parent);
                        }
                    });
                }

                // Walk forward from Composite(s) through Verify -> AC -> Test -> Journey / TestSummary
                const fwdQueue = [...compositeNodes];
                const affectedAcs = [];
                while (fwdQueue.length > 0) {
                    const curr = fwdQueue.shift();
                    curr.outgoers('edge[relation = "Verify"], edge[relation = "Test"]').forEach(edge => {
                        downstreamEdges.merge(edge);
                        const nxt = edge.target();
                        if (!visitedDown.has(nxt.id())) {
                            visitedDown.add(nxt.id());
                            downstreamNodes.merge(nxt);
                            if (nxt.data("kind") === "AC") {
                                affectedAcs.push(nxt);
                            }
                            fwdQueue.push(nxt);
                        }
                    });
                }

                // Highlight LateralImpact edges connected to affected ACs
                affectedAcs.forEach(acNode => {
                    acNode.connectedEdges('edge[relation = "LateralImpact"]').forEach(edge => {
                        lateralEdges.merge(edge);
                        const other = edge.source().id() === acNode.id() ? edge.target() : edge.source();
                        if (!visitedDown.has(other.id())) {
                            lateralNodes.merge(other);
                        }
                    });
                });
            } else {
                // 1. Upstream: walk backwards along non-LateralImpact edges
                const upQueue = [target];
                const visitedUp = new Set([nodeId]);
                const upstreamComposites = [];

                while (upQueue.length > 0) {
                    const curr = upQueue.shift();
                    curr.incomers('edge[relation != "LateralImpact"]').forEach(edge => {
                        upstreamEdges.merge(edge);
                        const src = edge.source();
                        if (!visitedUp.has(src.id())) {
                            visitedUp.add(src.id());
                            upstreamNodes.merge(src);
                            if (src.data("kind") === "Composite") {
                                upstreamComposites.push(src);
                            }
                            upQueue.push(src);
                        }
                    });
                }

                // If an AC/Journey/TestSummary is selected, include Derive children of its upstream Composites in upstream
                if (kind === "AC" || kind === "Journey" || kind === "TestSummary") {
                    const deriveQueue = [...upstreamComposites];
                    while (deriveQueue.length > 0) {
                        const comp = deriveQueue.shift();
                        comp.outgoers('edge[relation = "Derive"]').forEach(edge => {
                            upstreamEdges.merge(edge);
                            const child = edge.target();
                            if (!visitedUp.has(child.id())) {
                                visitedUp.add(child.id());
                                upstreamNodes.merge(child);
                                deriveQueue.push(child);
                            }
                        });
                    }
                }

                // 2. Downstream: walk forwards along non-LateralImpact edges
                const downQueue = [target];
                const visitedDown = new Set([nodeId]);
                const ownOrDownAcs = [];
                if (kind === "AC") {
                    ownOrDownAcs.push(target);
                }

                while (downQueue.length > 0) {
                    const curr = downQueue.shift();
                    curr.outgoers('edge[relation != "LateralImpact"]').forEach(edge => {
                        downstreamEdges.merge(edge);
                        const nxt = edge.target();
                        if (!visitedDown.has(nxt.id())) {
                            visitedDown.add(nxt.id());
                            downstreamNodes.merge(nxt);
                            if (nxt.data("kind") === "AC") {
                                ownOrDownAcs.push(nxt);
                            }
                            downQueue.push(nxt);
                        }
                    });
                }

                // For Atomic/Prohibit, also find its owning AC(s) via parent Composite -> Verify for LateralImpact context
                if (kind === "Atomic" || kind === "Prohibit") {
                    upstreamComposites.forEach(comp => {
                        comp.outgoers('edge[relation = "Verify"]').forEach(edge => {
                            const ac = edge.target();
                            if (ac.data("kind") === "AC") {
                                ownOrDownAcs.push(ac);
                            }
                        });
                    });
                }

                // 3. LateralImpact: edges connected to target AC or owning AC(s)
                const seenAcIds = new Set();
                ownOrDownAcs.forEach(acNode => {
                    if (seenAcIds.has(acNode.id())) {
                        return;
                    }
                    seenAcIds.add(acNode.id());
                    acNode.connectedEdges('edge[relation = "LateralImpact"]').forEach(edge => {
                        lateralEdges.merge(edge);
                        const other = edge.source().id() === acNode.id() ? edge.target() : edge.source();
                        if (other.id() !== nodeId) {
                            lateralNodes.merge(other);
                        }
                    });
                });
            }

            upstreamNodes.removeClass("dimmed").addClass("hl-upstream");
            upstreamEdges.removeClass("dimmed").addClass("hl-upstream");
            downstreamNodes.removeClass("dimmed").addClass("hl-downstream");
            downstreamEdges.removeClass("dimmed").addClass("hl-downstream");
            lateralNodes.removeClass("dimmed").addClass("hl-lateral");
            lateralEdges.removeClass("dimmed").addClass("hl-lateral");
        });
    },

    render: function (containerId, graphDto, dotNetRef, selectedNodeId) {
        const ready = this._ensureReady();
        if (!ready.ok) {
            return ready;
        }

        const container = document.getElementById(containerId);
        if (!container) {
            return { ok: false, error: "Graph rendering container was not found." };
        }

        this.dispose(containerId);

        try {
            const elements = [];
            const nodes = (graphDto && Array.isArray(graphDto.nodes)) ? graphDto.nodes : [];
            const edges = (graphDto && Array.isArray(graphDto.edges)) ? graphDto.edges : [];

            for (const n of nodes) {
                elements.push({
                    group: "nodes",
                    data: {
                        id: n.id,
                        kind: n.kind,
                        label: n.label,
                        fullTitle: n.fullTitle,
                        subKind: n.subKind || ""
                    }
                });
            }

            for (const e of edges) {
                elements.push({
                    group: "edges",
                    data: {
                        id: e.id,
                        source: e.source,
                        target: e.target,
                        relation: e.relation,
                        label: e.label || ""
                    }
                });
            }

            const cy = window.cytoscape({
                container: container,
                elements: elements,
                style: this._buildStyle(),
                minZoom: 0.25,
                maxZoom: 2.2,
                wheelSensitivity: 0.25
            });

            // Exclude LateralImpact from dagre layout so all ACs align vertically in the center column
            cy.elements('node, edge[relation != "LateralImpact"]').layout({
                name: "dagre",
                rankDir: "LR",
                nodeSep: 36,
                rankSep: 88,
                edgeSep: 18,
                padding: 28,
                animate: false
            }).run();

            cy.fit(undefined, 32);

            cy.on("tap", "node", evt => {
                const clickedId = evt.target.id();
                this._applyHighlight(cy, clickedId);
                if (dotNetRef) {
                    dotNetRef.invokeMethodAsync("OnNodeSelected", clickedId).catch(() => {});
                }
            });

            cy.on("tap", evt => {
                if (evt.target === cy) {
                    this._applyHighlight(cy, null);
                    if (dotNetRef) {
                        dotNetRef.invokeMethodAsync("OnNodeSelected", null).catch(() => {});
                    }
                }
            });

            if (selectedNodeId) {
                this._applyHighlight(cy, selectedNodeId);
            }

            this._instances.set(containerId, cy);
            return { ok: true, error: null };
        } catch (err) {
            return {
                ok: false,
                error: "Error while rendering graph: " + (err && err.message ? err.message : String(err))
            };
        }
    },

    selectNode: function (containerId, nodeId) {
        const cy = this._instances.get(containerId);
        if (!cy) {
            return false;
        }
        const node = cy.getElementById(nodeId);
        if (!node || node.empty()) {
            return false;
        }
        this._applyHighlight(cy, nodeId);
        cy.animate({
            center: { eles: node },
            duration: 240
        });
        return true;
    },

    fit: function (containerId) {
        const cy = this._instances.get(containerId);
        if (!cy) {
            return false;
        }
        cy.fit(undefined, 32);
        return true;
    },

    resetSelection: function (containerId) {
        const cy = this._instances.get(containerId);
        if (!cy) {
            return false;
        }
        this._applyHighlight(cy, null);
        return true;
    },

    dispose: function (containerId) {
        const existing = this._instances.get(containerId);
        if (existing) {
            try {
                existing.destroy();
            } catch (_) {
                // Ignore teardown errors
            }
            this._instances.delete(containerId);
        }
    }
};

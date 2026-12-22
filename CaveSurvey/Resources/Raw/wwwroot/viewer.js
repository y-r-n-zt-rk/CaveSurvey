import * as THREE from "three";
import {OrbitControls} from "./three/OrbitControls.js";
import {generateProjectionSvg} from "./projection.js";

// ============================================================================
// DOM REFERENCES
// ============================================================================

const status = document.getElementById("status");

// Viewport & camera controls
const resetCameraButton = document.getElementById("resetCamera");
const opacitySlider = document.getElementById("wallOpacity");
const opacityValue = document.getElementById("opacityValue");

// Projection capture UI
const projectionCaptureControls = document.getElementById("projectionCaptureControls");
const projectionCaptureActions = document.getElementById("projectionCaptureActions");
const projectionViewStatus = document.getElementById("projectionViewStatus");
const projectionControls = document.getElementById("projectionControls");
const projectionStationControls = document.getElementById("projectionStationControls");
const projectionStationCompass = document.getElementById("projectionStationCompass");
const projectionFlipControls = document.getElementById("projectionFlipControls");
const createProjectionButton = document.getElementById("createProjection");
const exitProjectionButton = document.getElementById("exitProjection");
const snapProjectionButton = document.getElementById("snapProjection");
const projectionCompassResetButton = document.getElementById("projectionCompassReset");
const projectionCompassZeroButton = document.getElementById("projectionCompassZero");
const projectionCompassReverseButton = document.getElementById("projectionCompassReverse");
const projectionInclinationResetButton = document.getElementById("projectionInclinationReset");
const projectionInclinationZeroButton = document.getElementById("projectionInclinationZero");
const flipProjectionLegButton = document.getElementById("flipProjectionLeg");
const flipProjectionBranchButton = document.getElementById("flipProjectionBranch");

// Selection & editing UI
const selectionPanel = document.getElementById("selectionPanel");
const selectionTitle = document.getElementById("selectionTitle");
const selectionDetails = document.getElementById("selectionDetails");
const lrudSelection = document.getElementById("lrudSelection");
const editSelectionButton = document.getElementById("editSelection");
const clearSelectionButton = document.getElementById("clearSelection");

// LRUD editor UI
const lrudEditor = document.getElementById("lrudEditor");
const lrudDistance = document.getElementById("lrudDistance");
const lrudEditorError = document.getElementById("lrudEditorError");
const confirmLrudEditButton = document.getElementById("confirmLrudEdit");
const cancelLrudEditButton = document.getElementById("cancelLrudEdit");

// Wall shot editor UI
const wallShotEditor = document.getElementById("wallShotEditor");
const wallShotNameField = document.getElementById("wallShotNameField");
const wallShotName = document.getElementById("wallShotName");
const wallShotDistance = document.getElementById("wallShotDistance");
const wallShotCompass = document.getElementById("wallShotCompass");
const wallShotInclination = document.getElementById("wallShotInclination");
const wallShotNotesField = document.getElementById("wallShotNotesField");
const wallShotNotes = document.getElementById("wallShotNotes");
const wallShotEditorError = document.getElementById("wallShotEditorError");
const confirmWallShotEditButton = document.getElementById("confirmWallShotEdit");
const cancelWallShotEditButton = document.getElementById("cancelWallShotEdit");
const addWallShotButton = document.getElementById("addWallShot");
const deleteWallShotButton = document.getElementById("deleteWallShot");

// Anchor editor UI
const anchorEditor = document.getElementById("anchorEditor");
const anchorPointName = document.getElementById("anchorPointName");
const anchorCompass = document.getElementById("anchorCompass");
const anchorInclination = document.getElementById("anchorInclination");
const anchorNotes = document.getElementById("anchorNotes");
const anchorEditorError = document.getElementById("anchorEditorError");
const addAnchorPointButton = document.getElementById("addAnchorPoint");
const deleteAnchorPointButton = document.getElementById("deleteAnchorPoint");
const confirmAnchorButton = document.getElementById("confirmAnchor");
const cancelAnchorButton = document.getElementById("cancelAnchor");

// ============================================================================
// STATE & CONSTANTS
// ============================================================================

// Initial anchor input snapshots (declared after DOM refs to avoid TDZ errors)
const compass = Number(anchorCompass.value);
const inclination = Number(anchorInclination.value);

// Viewer & permissions state
let currentData = null;
let viewerMode = "Overview";
let permissions = {
    canEditCave: false,
    canEditAnchors: false
};

// Selection & picking state
let selectedObject = null;
let pointerStart = null;
let wallShotEditorMode = "edit";
const highlightedObjects = new Map();

const raycaster = new THREE.Raycaster();
const anchorRaycaster = new THREE.Raycaster();
const pointer = new THREE.Vector2();
raycaster.params.Line.threshold = 0.08;

// Camera movement state
let moveSensitivity = 1.0;
const baseMoveSpeed = 3.0;
const pressedKeys = new Set();
const movementKeys = new Set([
    "KeyW",
    "KeyA",
    "KeyS",
    "KeyD",
    "Space",
    "ShiftLeft",
    "ShiftRight"
]);
const horizontalInput = { x: 0, y: 0 };
const verticalInput = { x: 0, y: 0 };

const movementForward = new THREE.Vector3(0, 0, -1);
const movementRight = new THREE.Vector3();
const movementDirection = new THREE.Vector3();
const cameraDirection = new THREE.Vector3();
const worldUp = new THREE.Vector3(0, 1, 0);

let previousFrameTime = null;

// Orthographic projection capture state
let isProjectionCapture = false;
let isSavingProjection = false;
let projectionTarget = new THREE.Vector3();
let projectionRadius = 1;
let projectionHalfSize = 1;
let projectionAngle = 0;
let projectionTopDown = false;
let projectionDrag = null;
let projectionVisibility = null;

// ============================================================================
// THREE.JS SCENE, CAMERAS, RENDERER & MATERIALS
// ============================================================================

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x202020);

const camera = new THREE.PerspectiveCamera(
    45,
    window.innerWidth / window.innerHeight,
    0.01,
    10000
);
camera.position.set(10, 10, 10);

const projectionCamera = new THREE.OrthographicCamera(
    -1, 1, 1, -1, 0.01, 10000
);

const renderer = new THREE.WebGLRenderer({ antialias: true });
renderer.setPixelRatio(window.devicePixelRatio);
renderer.setSize(window.innerWidth, window.innerHeight);
document.body.appendChild(renderer.domElement);

const controls = new OrbitControls(camera, renderer.domElement);
controls.enableRotate = true;
controls.enableZoom = true;
controls.enablePan = true;
controls.enableDamping = true;

// Lighting
const ambientLight = new THREE.AmbientLight(0xffffff, 0.8);
scene.add(ambientLight);

const directionalLight = new THREE.DirectionalLight(0xffffff, 2);
directionalLight.position.set(5, 10, 7);
scene.add(directionalLight);

const fillLight = new THREE.DirectionalLight(0xffffff, 0.7);
fillLight.position.set(-5, -3, -5);
scene.add(fillLight);

// Scene groups
const stationGroup = new THREE.Group();
const centerlineGroup = new THREE.Group();
const wallShotGroup = new THREE.Group();
const lrudGroup = new THREE.Group();
const wallGroup = new THREE.Group();
const wireframeGroup = new THREE.Group();
const anchorGroup = new THREE.Group();

wireframeGroup.visible = false;
anchorGroup.visible = false;

scene.add(
    stationGroup,
    centerlineGroup,
    wallShotGroup,
    lrudGroup,
    wallGroup,
    wireframeGroup,
    anchorGroup
);

// Shared materials & geometries
const anchorMaterial = new THREE.MeshBasicMaterial({ color: 0xff4488 });
const anchorVectorMaterial = new THREE.LineBasicMaterial({ color: 0xff4488 });

const wallMaterial = new THREE.MeshStandardMaterial({
    color: 0xa9a9a9,
    roughness: 0.9,
    metalness: 0,
    flatShading: true,
    side: THREE.DoubleSide,
    polygonOffset: true,
    polygonOffsetFactor: 1,
    polygonOffsetUnits: 1
});

const wireframeMaterial = new THREE.LineBasicMaterial({ color: 0x555555 });
const stationMaterial = new THREE.MeshBasicMaterial({ color: 0xffffff });
const centerlineMaterial = new THREE.LineBasicMaterial({ color: 0x55aaff });
const wallShotMaterial = new THREE.LineBasicMaterial({ color: 0xffaa33 });
const wallStationMaterial = new THREE.MeshBasicMaterial({ color: 0xffaa33 });

const lrudColors = {
    L: 0xe9ae45,
    R: 0xc88cf0,
    U: 0x55cc88,
    D: 0xee6666
};

const lrudMaterials = {};
const lrudEndpointMaterials = {};

for (const direction of ["L", "R", "U", "D"]) {
    lrudMaterials[direction] = new THREE.LineBasicMaterial({ color: lrudColors[direction] });
    lrudEndpointMaterials[direction] = new THREE.MeshBasicMaterial({ color: lrudColors[direction] });
}

const stationGeometry = new THREE.SphereGeometry(0.07, 8, 8);
const endpointGeometry = new THREE.SphereGeometry(0.04, 8, 8);

// ============================================================================
// C# HYBRIDWEBVIEW BRIDGE & LIFECYCLE
// ============================================================================

window.addEventListener("HybridWebViewMessageReceived", event => {
    try {
        const data = JSON.parse(event.detail.message);

        if (data.messageType === "cameraSettings") {
            applyCameraSettings(data.cameraSettings);
            return;
        }

        if (data.messageType === "projectionSaved") {
            finishProjectionSave();
            if (isProjectionCapture) {
                updateProjectionCamera();
                projectionViewStatus.textContent += "\nSaved: " + data.name;
            }
            return;
        }

        if (data.messageType === "projectionError") {
            finishProjectionSave();
            alert("Projection error:\n" + data.message);
            return;
        }

        const isFirstLoad = currentData === null;
        if (isFirstLoad) {
            applyCameraSettings(data.cameraSettings);
            configureViewer(data.viewerMode, data.permissions);
        }

        drawCave(data, !isFirstLoad);
    } catch (error) {
        finishProjectionSave();
        status.textContent = "ERROR:\n" + error.message;
    }
});

// Request initial survey data from C#
try {
    status.textContent = "Requesting survey data...";
    window.HybridWebView.SendRawMessage("ready");
} catch (error) {
    status.textContent = "Communication error:\n" + error.message;
}

// ============================================================================
// VIEWPORT & CAMERA CONTROLS
// ============================================================================

window.addEventListener("resize", () => {
    if (isProjectionCapture) {
        resizeProjectionCamera();
    }

    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
});

resetCameraButton.addEventListener("click", () => {
    if (!isProjectionCapture) {
        controls.reset();
    }
});

opacitySlider.addEventListener("input", () => {
    const opacity = Number(opacitySlider.value) / 100;

    wallMaterial.opacity = opacity;
    wallMaterial.transparent = opacity < 1;
    wallMaterial.depthWrite = opacity === 1;
    wallMaterial.needsUpdate = true;

    opacityValue.textContent = opacitySlider.value + "%";
});

// Keyboard movement tracking (ignore typing inside form controls)
window.addEventListener("keydown", event => {
    if (!movementKeys.has(event.code)) {
        return;
    }

    if (
        event.target instanceof HTMLElement &&
        event.target.matches("input, textarea, select, button, [contenteditable]")
    ) {
        return;
    }

    if (event.metaKey || event.ctrlKey || event.altKey) {
        return;
    }

    event.preventDefault();
    pressedKeys.add(event.code);
});

window.addEventListener("keyup", event => {
    pressedKeys.delete(event.code);
});

window.addEventListener("blur", () => {
    pressedKeys.clear();
});

document.addEventListener("visibilitychange", () => {
    if (document.hidden) {
        pressedKeys.clear();
    }
});

// Touch/virtual joysticks
bindJoystick("horizontalJoystick", horizontalInput);
bindJoystick("verticalJoystick", verticalInput, true);

// Layer visibility toggles
bindVisibility("showWalls", wallGroup);
bindVisibility("showWireframe", wireframeGroup);
bindVisibility("showStations", stationGroup);
bindVisibility("showCenterline", centerlineGroup);
bindVisibility("showWallShots", wallShotGroup);
bindVisibility("showLrud", lrudGroup);
bindVisibility("showAnchors", anchorGroup);

// ============================================================================
// POINTER PICKING & DRAGGING
// ============================================================================

renderer.domElement.addEventListener("pointerdown", event => {
    if (isProjectionCapture) {
        startProjectionDrag(event);
    }

    if (!event.isPrimary || event.button !== 0) {
        pointerStart = null;
        return;
    }

    pointerStart = {
        x: event.clientX,
        y: event.clientY,
        id: event.pointerId
    };
});

renderer.domElement.addEventListener("pointermove", event => {
    if (isProjectionCapture) {
        moveProjectionDrag(event);
    }

    if (!pointerStart || pointerStart.id !== event.pointerId) {
        return;
    }

    if (pointerDistance(event) > 5) {
        pointerStart = null;
    }
});

renderer.domElement.addEventListener("pointerup", event => {
    if (isProjectionCapture) {
        endProjectionDrag(event);
    }

    if (!pointerStart || pointerStart.id !== event.pointerId) {
        return;
    }

    const distance = pointerDistance(event);
    pointerStart = null;

    if (distance <= 5) {
        pickObject(event.clientX, event.clientY);
    }
});

renderer.domElement.addEventListener("pointercancel", event => {
    if (isProjectionCapture) {
        endProjectionDrag(event);
    }
    pointerStart = null;
});

renderer.domElement.addEventListener("lostpointercapture", event => {
    if (isProjectionCapture) {
        endProjectionDrag(event);
    }
});

// ============================================================================
// SELECTION & EDITORS (LRUD, WALL SHOTS, ANCHORS)
// ============================================================================

clearSelectionButton.addEventListener("click", clearSelection);

for (const button of lrudSelection.querySelectorAll("button")) {
    button.addEventListener("click", () => {
        selectLrudDirection(button.dataset.direction);
    });
}

editSelectionButton.addEventListener("click", () => {
    switch (selectedObject?.type) {
        case "lrud":
            openLrudEditor();
            break;
        case "wallShot":
            openWallShotEditor();
            break;
    }
});

// LRUD editor actions
confirmLrudEditButton.addEventListener("click", submitLrudEdit);
cancelLrudEditButton.addEventListener("click", closeLrudEditor);

lrudDistance.addEventListener("keydown", event => {
    if (event.key === "Enter") {
        event.preventDefault();
        submitLrudEdit();
    } else if (event.key === "Escape") {
        event.preventDefault();
        closeLrudEditor();
    }
});

// Wall shot editor actions
confirmWallShotEditButton.addEventListener("click", submitWallShotEdit);
cancelWallShotEditButton.addEventListener("click", closeWallShotEditor);
addWallShotButton.addEventListener("click", openAddWallShotEditor);
deleteWallShotButton.addEventListener("click", requestDeleteWallShot);

const wallShotInputs = [
    wallShotName,
    wallShotDistance,
    wallShotCompass,
    wallShotInclination
];

for (const input of wallShotInputs) {
    input.addEventListener("keydown", event => {
        if (event.key === "Enter") {
            event.preventDefault();
            submitWallShotEdit();
        } else if (event.key === "Escape") {
            event.preventDefault();
            input.blur();
            closeWallShotEditor();
        }
    });
}

// Anchor editor actions
addAnchorPointButton.addEventListener("click", openAnchorEditor);
deleteAnchorPointButton.addEventListener("click", requestAnchorDeletion);
confirmAnchorButton.addEventListener("click", confirmAnchorCreation);
cancelAnchorButton.addEventListener("click", closeAnchorEditor);

// ============================================================================
// PROJECTION CAPTURE CONTROLS
// ============================================================================

createProjectionButton.addEventListener("click", enterProjectionCapture);
exitProjectionButton.addEventListener("click", exitProjectionCapture);

projectionCompassResetButton.addEventListener("click", () => {
    sendProjectionRequest("setAllCompass");
});

projectionCompassZeroButton.addEventListener("click", () => {
    sendProjectionRequest("setAllCompass", 0);
});

projectionCompassReverseButton.addEventListener("click", () => {
    sendProjectionRequest("setAllCompass", 180);
});

projectionInclinationResetButton.addEventListener("click", () => {
    sendProjectionRequest("setAllInclination");
});

projectionInclinationZeroButton.addEventListener("click", () => {
    sendProjectionRequest("setAllInclination", 0);
});

projectionStationCompass.addEventListener("change", () => {
    if (selectedObject?.type !== "station") {
        return;
    }

    const value = projectionStationCompass.value;
    sendProjectionRequest(
        "setStationCompass",
        value === "original" ? null : Number(value),
        selectedObject.data.name
    );
});

flipProjectionLegButton.addEventListener("click", () => {
    if (selectedObject?.type !== "station") {
        return;
    }

    sendProjectionRequest("flipCompass", null, selectedObject.data.name);
});

flipProjectionBranchButton.addEventListener("click", () => {
    if (selectedObject?.type !== "station") {
        return;
    }

    sendProjectionRequest("flipDownstreamCompass", null, selectedObject.data.name);
});

snapProjectionButton.addEventListener("click", () => {
    if (!isProjectionCapture || !currentData || isSavingProjection) {
        return;
    }

    try {
        isSavingProjection = true;
        snapProjectionButton.disabled = true;
        snapProjectionButton.textContent = "Saving...";

        const svg = generateProjectionSvg(
            currentData.wallMesh,
            projectionCamera,
            currentData.anchors ?? []
        );

        window.HybridWebView.SendRawMessage(
            JSON.stringify({
                action: "saveProjection",
                svgContent: svg
            })
        );
    } catch (error) {
        finishProjectionSave();
        alert("Projection error:\n" + error.message);
    }
});

// ============================================================================
// RENDER LOOP
// ============================================================================

renderer.setAnimationLoop(time => {
    const deltaTime = previousFrameTime === null
        ? 0
        : Math.min((time - previousFrameTime) / 1000, 0.05);

    previousFrameTime = time;
    updateCameraMovement(deltaTime);

    if (isProjectionCapture) {
        renderer.render(scene, projectionCamera);
    } else {
        controls.update();
        renderer.render(scene, camera);
    }
});

// ============================================================================
// FUNCTIONS
// ============================================================================

// Geometry & math helpers

// Convert station coordinates.
function position(station) {
    return new THREE.Vector3(station.x, station.y, station.z);
}

function getAnchorDirection(compass, inclination) {

    const c = THREE.MathUtils.degToRad(compass);

    const i = THREE.MathUtils.degToRad(inclination);

    return new THREE.Vector3(
        Math.cos(i) * Math.sin(c),

        Math.sin(i),

        -Math.cos(i) * Math.cos(c)
    ).normalize();
}

function calculateAnchorIntersection(stationName, compass, inclination) {

    if (!currentData) {
        throw new Error("Survey geometry is not loaded.");
    }

    if (
        !Number.isFinite(compass) ||
        compass < 0 ||
        compass > 360
    ) {
        throw new Error(
            "Compass must be between 0 and 360 degrees."
        );
    }

    if (
        !Number.isFinite(inclination) ||
        inclination < -90 ||
        inclination > 90
    ) {
        throw new Error(
            "Inclination must be between -90 and 90 degrees."
        );
    }

    const station = currentData.stations.find(s =>
        s.name === stationName &&
        !s.isWallShot
    );

    if (!station) {
        throw new Error("Parent station was not found.");
    }

    if (wallGroup.children.length === 0) {
        throw new Error("No cave wall mesh is available.");
    }

    const origin = position(station);

    const direction = getAnchorDirection(
        compass,
        inclination
    );

    // Ensure mesh world coordinates are current.

    wallGroup.updateWorldMatrix(true, true);

    anchorRaycaster.set(origin, direction);

    // Ignore intersections at the ray origin.

    anchorRaycaster.near = 0.000001;

    anchorRaycaster.far = Infinity;

    const intersections =
        anchorRaycaster.intersectObjects(
            wallGroup.children,
            false
        );

    const hit = intersections.find(intersection =>
        Number.isFinite(intersection.distance) &&
        intersection.distance > 0.000001
    );

    if (!hit) {
        return null;
    }

    return {

        stationName: station.name,

        compass: compass,

        inclination: inclination,

        distance: hit.distance * 100,

        x: hit.point.x,

        y: hit.point.y,

        z: hit.point.z
    };
}

function formatNumber(value) {

    return Number(value).toFixed(2);
}

function formatDistance(meters) {

    return formatNumber(meters * 100) + " cm";
}

function getStationConnections(stationName) {

    const incomingLeg = currentData.legs.find(
        leg =>
            leg.to === stationName &&
            !leg.isWallShot
    );

    const outgoingLegs = currentData.legs.filter(
        leg => leg.from === stationName
    );

    const outgoingStations = outgoingLegs
        .filter(leg => !leg.isWallShot)
        .map(leg => leg.to);

    const wallShots = outgoingLegs
        .filter(leg => leg.isWallShot)
        .map(leg => leg.to);

    return {
        from: incomingLeg?.from ?? null,
        outgoingStations,
        wallShots
    };
}

function suggestPointName(stationName, tag) {

    const usedNames = new Set(
        [
            ...(currentData.stations ?? []),
            ...(currentData.anchors ?? [])
        ].map(item => item.name.toLowerCase())
    );

    const baseName = stationName + tag;

    let name = baseName;
    let index = 2;

    while (usedNames.has(name.toLowerCase())) {
        name = baseName + index;
        index++;
    }

    return name;
}

// Scene rendering

// Remove previously rendered objects.
function clearGroup(group) {
    while (group.children.length > 0) {
        const object = group.children[0];
        group.remove(object);

        // Keep shared station and endpoint geometry.
        if (
            object.geometry &&
            object.geometry !== stationGeometry &&
            object.geometry !== endpointGeometry
        ) {
            object.geometry.dispose();
        }
    }
}

// Render the wall mesh calculated by C#.
function drawWalls(meshData) {
    clearGroup(wallGroup);
    clearGroup(wireframeGroup);

    if (
        !meshData ||
        meshData.vertices.length === 0 ||
        meshData.indices.length === 0
    ) {
        return;
    }

    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute(
        "position",
        new THREE.Float32BufferAttribute(meshData.vertices, 3)
    );
    geometry.setIndex(meshData.indices);
    geometry.computeVertexNormals();

    const mesh = new THREE.Mesh(geometry, wallMaterial);
    wallGroup.add(mesh);

    // Create a separate wireframe.
    const wireframeGeometry = new THREE.WireframeGeometry(geometry);
    const wireframe = new THREE.LineSegments(wireframeGeometry, wireframeMaterial);
    wireframeGroup.add(wireframe);
}

// Draw an LRUD vector.
function drawLrudVector(vector) {
    if (vector.length === 0) {
        return;
    }

    const start = new THREE.Vector3(vector.startX, vector.startY, vector.startZ);
    const end = new THREE.Vector3(vector.endX, vector.endY, vector.endZ);

    const geometry = new THREE.BufferGeometry().setFromPoints([start, end]);
    const line = new THREE.Line(geometry, lrudMaterials[vector.direction]);
    line.userData = {
        type: "lrud",
        data: vector
    };
    lrudGroup.add(line);

    const endpoint = new THREE.Mesh(
        endpointGeometry,
        lrudEndpointMaterials[vector.direction]
    );
    endpoint.position.copy(end);
    endpoint.userData = {
        type: "lrud",
        data: vector
    };
    lrudGroup.add(endpoint);
}

//draw anchors
function drawAnchor(anchor, parent) {

    const start = position(parent);

    const end = position(anchor);

    // Anchor vector.

    const geometry =
        new THREE.BufferGeometry()
            .setFromPoints([start, end]);

    const line = new THREE.Line(
        geometry,
        anchorVectorMaterial
    );

    line.userData = {
        type: "anchor",
        data: anchor
    };

    anchorGroup.add(line);

    // Anchor endpoint.

    const marker = new THREE.Mesh(
        stationGeometry,
        anchorMaterial
    );

    marker.position.copy(end);

    marker.userData = {
        type: "anchor",
        data: anchor
    };

    anchorGroup.add(marker);
}

// Draw the entire cave.
function drawCave(data, preserveView = false) {

    const previousSelection =
        preserveView && selectedObject
            ? {
                type: selectedObject.type,
                name: selectedObject.data.name,
                stationName: selectedObject.data.stationName,
                direction: selectedObject.data.direction
            }
            : null;

    clearSelection();

    currentData = data;

    updateProjectionControls();
    clearGroup(stationGroup);
    clearGroup(centerlineGroup);
    clearGroup(wallShotGroup);
    clearGroup(lrudGroup);
    clearGroup(anchorGroup);

    const stations = new Map();

    // Station markers
    for (const station of data.stations) {
        stations.set(station.name, station);

        const marker = new THREE.Mesh(
            stationGeometry,
            station.isWallShot ? wallStationMaterial : stationMaterial
        );
        marker.position.copy(position(station));
        marker.userData = {
            type: station.isWallShot
                ? "wallShot"
                : "station",

            data: station
        };

        if (station.isWallShot) {
            wallShotGroup.add(marker);
        } else {
            stationGroup.add(marker);
        }
    }

    // Survey legs
    for (const leg of data.legs) {
        const from = stations.get(leg.from);
        const to = stations.get(leg.to);

        if (!from || !to) {
            continue;
        }

        const points = [position(from), position(to)];
        const geometry = new THREE.BufferGeometry().setFromPoints(points);

        const material = leg.isWallShot
            ? wallShotMaterial
            : centerlineMaterial;

        const line = new THREE.Line(geometry, material);

        line.userData = {
            type: leg.isWallShot ? "wallShot" : "station",
            data: to
        };

        const group = leg.isWallShot
            ? wallShotGroup
            : centerlineGroup;

        group.add(line);
    }

    // LRUD vectors
    for (const vector of data.lrudVectors) {
        drawLrudVector(vector);
    }

    // Anchor points

    for (const anchor of data.anchors ?? []) {

        const parent = stations.get(
            anchor.stationName
        );

        if (!parent) {
            continue;
        }

        drawAnchor(anchor, parent);
    }

    // Cave walls
    drawWalls(data.wallMesh);

    if (!preserveView) {

        fitCamera(
            data.stations,
            data.lrudVectors,
            data.anchors ?? []
        );
    }

    const wallShots = data.stations.filter((s) => s.isWallShot).length;
    const visibleLrud = data.lrudVectors.filter((v) => v.length > 0).length;
    const vertexCount = data.wallMesh.vertices.length / 3;
    const triangleCount = data.wallMesh.indices.length / 3;

    status.textContent =
        "Cave loaded successfully\n" +
        "Stations: " +
        (data.stations.length - wallShots) +
        "\n" +
        "Wall shots: " +
        wallShots +
        "\n" +
        "Survey vectors: " +
        data.legs.length +
        "\n" +
        "LRUD vectors: " +
        visibleLrud +
        "\n" +
        "Wall vertices: " +
        vertexCount +
        "\n" +
        "Wall triangles: " +
        triangleCount;

    if (
        viewerMode === "SrtEditor" ||
        viewerMode === "MapProjection"
    ) {
        status.textContent +=
            "\nAnchor points: " +
            (data.anchors?.length ?? 0);
    }

    if (previousSelection) {

        if (previousSelection.type === "lrud") {

            const vector = data.lrudVectors.find(v =>
                v.stationName === previousSelection.stationName &&
                v.direction === previousSelection.direction
            );

            if (vector) {

                selectObject({
                    type: "lrud",
                    data: vector
                });
            }

        } else if (previousSelection.type === "anchor") {

            const anchor = (data.anchors ?? []).find(a =>
                a.name === previousSelection.name
            );

            if (anchor) {

                selectObject({
                    type: "anchor",
                    data: anchor
                });
            }

        } else {

            const station = data.stations.find(s =>
                s.name === previousSelection.name
            );

            if (station) {

                selectObject({
                    type: previousSelection.type,
                    data: station
                });
            }
        }
    }
}

// Selection & highlighting

//selection

function clearSelection() {

    for (const [object, originalMaterial]
        of highlightedObjects) {

        object.material.dispose();

        object.material = originalMaterial;
    }

    highlightedObjects.clear();

    selectedObject = null;

    selectionPanel.hidden = true;

    lrudSelection.hidden = true;

    editSelection.hidden = true;

    lrudEditor.hidden = true;

    wallShotEditor.hidden = true;

    wallShotEditorError.textContent = "";

    selectionDetails.hidden = false;

    document.getElementById("clearSelection").hidden = false;

    addWallShot.hidden = true;

    deleteWallShot.hidden = true;

    addAnchorPoint.hidden = true;

    deleteAnchorPoint.hidden = true;

    anchorEditor.hidden = true;

    anchorEditorError.textContent = "";

    wallShotNameField.hidden = true;

    wallShotNotesField.hidden = true;

    wallShotEditorMode = "edit";

    projectionStationControls.hidden = true;
}

function highlightObject(object) {

    if (highlightedObjects.has(object))
        return;

    highlightedObjects.set(
        object,
        object.material
    );

    object.material = object.material.clone();

    object.material.color.set(0xffff00);
}

function highlightSelection(selection) {

    const groups = [
        stationGroup,
        centerlineGroup,
        wallShotGroup,
        lrudGroup,
        anchorGroup
    ];

    for (const group of groups) {

        if (!group.visible) {
            continue;
        }

        for (const object of group.children) {

            const info = object.userData;

            if (
                info.type === selection.type &&
                info.data === selection.data
            ) {
                highlightObject(object);
            }
        }
    }
}

function selectObject(selection) {

    const canSelect =
        selection.type === "station" ||

        (
            viewerMode === "CaveEditor" &&
            (
                selection.type === "lrud" ||
                selection.type === "wallShot"
            )
        ) ||

        (
            (
                viewerMode === "SrtEditor" ||
                viewerMode === "MapProjection"
            ) &&
            selection.type === "anchor"
        );

    if (!canSelect) {
        return;
    }

    clearSelection();

    selectedObject = selection;

    const data = selection.data;

    highlightSelection(selection);

    switch (selection.type) {

        case "station": {

            const connections =
                getStationConnections(data.name);

            selectionTitle.textContent =
                "Station " + data.name;

            selectionDetails.textContent =
                "From: " +
                (connections.from ?? "Entrance") + "\n" +

                "Outgoing stations: " +
                (connections.outgoingStations.join(", ") ||
                    "None") + "\n" +

                "Wall shots: " +
                (connections.wallShots.join(", ") ||
                    "None") + "\n\n" +

                "Notes: " + (data.notes || "—");

            if (viewerMode === "MapProjection") {

                updateProjectionStationControls(
                    selectedObject.data
                );
            }

            lrudSelection.hidden =
                viewerMode !== "CaveEditor";

            addWallShot.hidden = !permissions.canEditCave;

            addAnchorPoint.hidden =
                !permissions.canEditAnchors ||
                data.isWallShot;

            break;
        }

        case "lrud":

            selectionTitle.textContent =
                data.stationName + " — " + data.direction;

            selectionDetails.textContent =
                "Distance: " +
                formatDistance(data.length) + "\n" +

                "Compass: " +
                formatNumber(data.compass) + "°\n" +

                "Inclination: " +
                formatNumber(data.inclination) + "°";

            editSelection.hidden = !permissions.canEditCave;

            break;

        case "wallShot": {

            const incomingLeg = currentData.legs.find(
                leg =>
                    leg.isWallShot &&
                    leg.to === data.name
            );

            selectionTitle.textContent =
                "Wall shot " + data.name;

            selectionDetails.textContent =
                "From: " +
                (incomingLeg?.from ?? "—") + "\n" +

                "Distance: " +
                formatNumber(incomingLeg.distance) + " cm\n" +

                "Compass: " +
                formatNumber(incomingLeg.compass) + "°\n" +

                "Inclination: " +
                formatNumber(incomingLeg.inclination) + "°\n\n" +

                "Notes: " + (data.notes || "—");

            editSelection.hidden =
                !permissions.canEditCave;

            deleteWallShot.hidden = !permissions.canEditCave;

            break;
        }

        case "anchor": {

            selectionTitle.textContent =
                "Anchor point " + data.name;

            selectionDetails.textContent =
                "From: " +
                data.stationName + "\n" +

                "Distance: " +
                formatNumber(data.distance) + " cm\n" +

                "Compass: " +
                formatNumber(data.compass) + "°\n" +

                "Inclination: " +
                formatNumber(data.inclination) + "°\n\n" +

                "Notes: " + (data.notes || "—");

            deleteAnchorPoint.hidden =
                !permissions.canEditAnchors;

            break;
        }

        default:
            return;
    }

    selectionPanel.hidden = false;
}

// Cave editing (LRUD & wall shots)

function selectLrudDirection(direction) {

    if (!currentData ||
        selectedObject?.type !== "station" ||
        viewerMode !== "CaveEditor") {

        return;
    }

    const stationName = selectedObject.data.name;

    const vector = currentData.lrudVectors.find(
        v => v.stationName === stationName &&
            v.direction === direction
    );

    if (!vector)
        return;

    selectObject({
        type: "lrud",
        data: vector
    });
}

function openLrudEditor() {

    if (!permissions.canEditCave ||
        selectedObject?.type !== "lrud") {
        return;
    }

    lrudDistance.value =
        Number((selectedObject.data.length * 100).toFixed(8));

    lrudEditorError.textContent = "";

    selectionDetails.hidden = true;

    editSelection.hidden = true;

    lrudEditor.hidden = false;

    document.getElementById("clearSelection").hidden = true;

    lrudDistance.focus();

    lrudDistance.select();
}

function closeLrudEditor() {

    lrudEditor.hidden = true;

    lrudEditorError.textContent = "";

    selectionDetails.hidden = false;

    editSelection.hidden =
        !permissions.canEditCave ||
        selectedObject?.type !== "lrud";

    document.getElementById("clearSelection").hidden = false;
}

function submitLrudEdit() {

    if (!permissions.canEditCave ||
        selectedObject?.type !== "lrud") {
        return;
    }

    const value = lrudDistance.value.trim();

    const distance = Number(value);

    if (value === "" ||
        !Number.isFinite(distance) ||
        distance < 0) {

        lrudEditorError.textContent =
            "Enter a valid non-negative distance.";

        return;
    }

    const request = {
        action: "editLrud",

        stationName:
        selectedObject.data.stationName,

        direction:
        selectedObject.data.direction,

        distance: distance
    };

    try {

        window.HybridWebView.SendRawMessage(
            JSON.stringify(request)
        );

        lrudDistance.blur();

    } catch (error) {

        lrudEditorError.textContent = error.message;
    }
}

function openWallShotEditor() {

    if (!permissions.canEditCave ||
        selectedObject?.type !== "wallShot") {
        return;
    }

    const leg = currentData.legs.find(
        leg =>
            leg.isWallShot &&
            leg.to === selectedObject.data.name
    );

    if (!leg)
        return;

    wallShotEditorMode = "edit";

    wallShotNameField.hidden = true;

    wallShotNotesField.hidden = true;

    wallShotDistance.value = leg.distance;

    wallShotCompass.value = leg.compass;

    wallShotInclination.value = leg.inclination;

    wallShotEditorError.textContent = "";

    selectionDetails.hidden = true;

    editSelection.hidden = true;

    deleteWallShot.hidden = true;

    addWallShot.hidden = true;

    wallShotEditor.hidden = false;

    document.getElementById("clearSelection").hidden = true;

    wallShotDistance.focus();
}

function openAddWallShotEditor() {

    if (!permissions.canEditCave ||
        selectedObject?.type !== "station") {
        return;
    }

    wallShotEditorMode = "add";

    const stationName = selectedObject.data.name;

    selectionTitle.textContent =
        "Add wall shot — " + stationName;

    wallShotNameField.hidden = false;

    wallShotNotesField.hidden = false;

    wallShotName.value =
        suggestPointName(stationName, "ws");

    wallShotDistance.value = "";

    wallShotCompass.value = "";

    wallShotInclination.value = "";

    wallShotNotes.value = "";

    wallShotEditorError.textContent = "";

    selectionDetails.hidden = true;

    lrudSelection.hidden = true;

    editSelection.hidden = true;

    deleteWallShot.hidden = true;

    addWallShot.hidden = true;

    wallShotEditor.hidden = false;

    document.getElementById("clearSelection").hidden = true;

    wallShotDistance.focus();
}

function closeWallShotEditor() {

    wallShotEditor.hidden = true;

    wallShotEditorError.textContent = "";

    wallShotNameField.hidden = true;

    wallShotNotesField.hidden = true;

    wallShotEditorMode = "edit";

    if (selectedObject) {

        selectObject(selectedObject);

    } else {

        clearSelection();
    }
}

function submitWallShotEdit() {

    if (!permissions.canEditCave ||
        !selectedObject) {
        return;
    }

    const isAdding =
        wallShotEditorMode === "add";

    if (isAdding &&
        selectedObject.type !== "station") {
        return;
    }

    if (!isAdding &&
        selectedObject.type !== "wallShot") {
        return;
    }

    const distanceText =
        wallShotDistance.value.trim();

    const compassText =
        wallShotCompass.value.trim();

    const inclinationText =
        wallShotInclination.value.trim();

    const distance = Number(distanceText);

    const compass = Number(compassText);

    const inclination = Number(inclinationText);

    if (distanceText === "" ||
        !Number.isFinite(distance) ||
        distance < 0) {

        wallShotEditorError.textContent =
            "Enter a valid non-negative distance.";

        return;
    }

    if (compassText === "" ||
        !Number.isFinite(compass) ||
        compass < 0 ||
        compass > 360) {

        wallShotEditorError.textContent =
            "Compass must be between 0 and 360 degrees.";

        return;
    }

    if (inclinationText === "" ||
        !Number.isFinite(inclination) ||
        inclination < -90 ||
        inclination > 90) {

        wallShotEditorError.textContent =
            "Inclination must be between -90 and 90 degrees.";

        return;
    }

    let request;

    if (isAdding) {

        const name = wallShotName.value.trim();

        if (name === "") {

            wallShotEditorError.textContent =
                "Enter a wall shot name.";

            return;
        }

        if (!name.toLowerCase().includes("ws")) {

            wallShotEditorError.textContent =
                "Wall shot names must contain 'ws'.";

            return;
        }

        if (name.toLowerCase().includes("ap")) {

            wallShotEditorError.textContent =
                "Wall shot names must not contain 'ap'.";

            return;
        }

        const nameExists = currentData.stations.some(
            station =>
                station.name.toLowerCase() ===
                name.toLowerCase()
        );

        if (nameExists) {

            wallShotEditorError.textContent =
                "This station or wall shot name already exists.";

            return;
        }

        request = {

            action: "addWallShot",

            stationName: selectedObject.data.name,

            wallShotName: name,

            distance: distance,

            compass: compass,

            inclination: inclination,

            notes: wallShotNotes.value.trim()
        };

    } else {

        request = {

            action: "editWallShot",

            wallShotName: selectedObject.data.name,

            distance: distance,

            compass: compass,

            inclination: inclination
        };
    }

    try {

        window.HybridWebView.SendRawMessage(
            JSON.stringify(request)
        );

        document.activeElement?.blur();

    } catch (error) {

        wallShotEditorError.textContent =
            error.message;
    }
}

function requestDeleteWallShot() {

    if (!permissions.canEditCave ||
        selectedObject?.type !== "wallShot") {
        return;
    }

    const request = {

        action: "deleteWallShot",

        wallShotName: selectedObject.data.name
    };

    try {

        window.HybridWebView.SendRawMessage(
            JSON.stringify(request)
        );

    } catch (error) {

        alert(error.message);
    }
}

// Anchor editing

//anchor edit funcs

function openAnchorEditor() {

    if (
        !permissions.canEditAnchors ||
        selectedObject?.type !== "station" ||
        selectedObject.data.isWallShot
    ) {
        return;
    }

    const stationName = selectedObject.data.name;

    anchorPointName.value =
        suggestPointName(stationName, "ap");

    anchorCompass.value = "";

    anchorInclination.value = "";

    anchorNotes.value = "";

    anchorEditorError.textContent = "";

    selectionTitle.textContent =
        "Add anchor point at " + stationName;

    selectionDetails.hidden = true;

    addAnchorPoint.hidden = true;

    document.getElementById("clearSelection").hidden = true;

    anchorEditor.hidden = false;

    anchorCompass.focus();
}

function closeAnchorEditor() {

    anchorEditor.hidden = true;

    anchorEditorError.textContent = "";

    if (selectedObject) {

        selectObject(selectedObject);

    } else {

        clearSelection();
    }
}

function confirmAnchorCreation() {

    if (
        !permissions.canEditAnchors ||
        selectedObject?.type !== "station" ||
        selectedObject.data.isWallShot
    ) {
        return;
    }

    anchorEditorError.textContent = "";

    const name = anchorPointName.value.trim();

    if (!name) {

        anchorEditorError.textContent =
            "Enter an anchor point name.";

        return;
    }

    if (!name.toLowerCase().includes("ap")) {

        anchorEditorError.textContent =
            "Anchor point names must contain 'ap'.";

        return;
    }

    if (name.toLowerCase().includes("ws")) {

        anchorEditorError.textContent =
            "Anchor point names must not contain 'ws'.";

        return;
    }

    const nameExists = [

        ...(currentData.stations ?? []),

        ...(currentData.anchors ?? [])

    ].some(item =>
        item.name.toLowerCase() === name.toLowerCase()
    );

    if (nameExists) {

        anchorEditorError.textContent =
            "This name already exists.";

        return;
    }

    if (
        anchorCompass.value.trim() === "" ||
        anchorInclination.value.trim() === ""
    ) {

        anchorEditorError.textContent =
            "Enter compass and inclination.";

        return;
    }

    try {

        const result = calculateAnchorIntersection(
            selectedObject.data.name,

            compass,

            inclination
        );

        if (!result) {

            anchorEditorError.textContent =
                "No wall intersection found in this direction.";

            return;
        }

        const request = {

            action: "addAnchorPoint",

            stationName: selectedObject.data.name,

            anchorPointName: name,

            distance: result.distance,

            compass: compass,

            inclination: inclination,

            notes: anchorNotes.value.trim()
        };

        window.HybridWebView.SendRawMessage(
            JSON.stringify(request)
        );

        closeAnchorEditor();

    } catch (error) {

        anchorEditorError.textContent =
            error.message;
    }
}

function requestAnchorDeletion() {

    if (
        !permissions.canEditAnchors ||
        selectedObject?.type !== "anchor"
    ) {
        return;
    }

    const request = {

        action: "deleteAnchorPoint",

        anchorPointName: selectedObject.data.name
    };

    try {

        window.HybridWebView.SendRawMessage(
            JSON.stringify(request)
        );

    } catch (error) {

        alert(error.message);
    }
}

// Raycasting & pointer selection

//raycasting

function pickObject(clientX, clientY) {

    if (isProjectionCapture) {
        return;
    }

    const rect =
        renderer.domElement.getBoundingClientRect();

    pointer.x =
        ((clientX - rect.left) / rect.width) * 2 - 1;

    pointer.y =
        -((clientY - rect.top) / rect.height) * 2 + 1;

    raycaster.setFromCamera(pointer, camera);

    const candidates = [];

    if (stationGroup.visible) {
        candidates.push(...stationGroup.children);
    }

    if (centerlineGroup.visible) {
        candidates.push(...centerlineGroup.children);
    }

    if (viewerMode === "CaveEditor") {

        if (lrudGroup.visible) {
            candidates.push(...lrudGroup.children);
        }

        if (wallShotGroup.visible) {
            candidates.push(...wallShotGroup.children);
        }
    }

    if (
        (
            viewerMode === "SrtEditor" ||
            viewerMode === "MapProjection"
        ) &&
        anchorGroup.visible
    ) {
        candidates.push(...anchorGroup.children);
    }

    const intersections =
        raycaster.intersectObjects(candidates, false);

    if (intersections.length === 0) {

        clearSelection();
        return;
    }

    selectObject(intersections[0].object.userData);
}

// Pointer selection
function pointerDistance(event) {
    return Math.hypot(
        event.clientX - pointerStart.x,
        event.clientY - pointerStart.y
    );
}

// Viewer configuration & visibility controls

function configureViewer(mode, editPermissions) {

    viewerMode = mode ?? "Overview";

    permissions = {
        canEditCave:
            viewerMode === "CaveEditor" &&
            editPermissions?.canEditCave === true,

        canEditAnchors:
            viewerMode === "SrtEditor" &&
            editPermissions?.canEditAnchors === true
    };

    const isCaveEditor = viewerMode === "CaveEditor";
    const isOverview = viewerMode === "Overview";
    const isProjection = viewerMode === "MapProjection";
    const isSrtEditor = viewerMode === "SrtEditor";

    const allowAnchors =
        isSrtEditor || isProjection;

    const allowWallShots =
        isCaveEditor || isOverview || isProjection;

    projectionControls.hidden = !isProjection;
    projectionCaptureControls.hidden = !isProjection;

    setVisibility("showWalls", true);
    setVisibility("showWireframe", false);
    setVisibility("showStations", true);
    setVisibility("showCenterline", true);
    setVisibility("showWallShots", allowWallShots);
    setVisibility("showLrud", isCaveEditor);
    setVisibility("showAnchors", allowAnchors);

    setControlAvailable("showWallShots", allowWallShots);
    setControlAvailable("showLrud", isCaveEditor);
    setControlAvailable("showAnchors", allowAnchors);

    setWallOpacity(30);

    const legend = document.getElementById("legend");

    if (legend) {
        legend.style.display = isCaveEditor ? "" : "none";
    }
}

// Visibility controls
function bindVisibility(id, group) {

    const checkbox =
        document.getElementById(id);

    group.visible = checkbox.checked;

    checkbox.addEventListener("change", () => {

        group.visible = checkbox.checked;

        if (!group.visible) {

            clearSelection();
        }
    });
}

function setVisibility(id, visible) {
    const checkbox = document.getElementById(id);
    checkbox.checked = visible;
    checkbox.dispatchEvent(new Event("change"));
}

function setControlAvailable(id, available) {
    const checkbox = document.getElementById(id);

    checkbox.disabled = !available;

    const label = checkbox.closest("label");

    if (label) {
        label.style.display = available ? "" : "none";
    }
}

function setWallOpacity(value) {
    opacitySlider.value = value;
    opacitySlider.dispatchEvent(new Event("input"));
}

// Camera & joystick controls

// Fit the cave in the camera.
function fitCamera(stations, lrudVectors, anchors = []) {
    if (stations.length === 0) {
        return;
    }

    const points = stations.map(position);

    for (const vector of lrudVectors) {
        points.push(new THREE.Vector3(vector.endX, vector.endY, vector.endZ));
    }

    for (const anchor of anchors) {

        points.push(position(anchor));
    }

    const bounds = new THREE.Box3().setFromPoints(points);
    const center = bounds.getCenter(new THREE.Vector3());
    const sphere = bounds.getBoundingSphere(new THREE.Sphere());

    const verticalFov = THREE.MathUtils.degToRad(camera.fov);
    const horizontalFov =
        2 * Math.atan(Math.tan(verticalFov / 2) * camera.aspect);
    const fov = Math.min(verticalFov, horizontalFov);

    const distance = Math.max(sphere.radius / Math.sin(fov / 2) * 1.15, 1);
    const direction = new THREE.Vector3(1, 0.5, 1).normalize();

    camera.position.copy(center).addScaledVector(direction, distance);
    controls.target.copy(center);

    controls.update();
    controls.saveState();
}

function applyCameraSettings(settings) {

    moveSensitivity =
        settings?.moveSensitivity ?? 1.0;

    controls.panSpeed = moveSensitivity;

    controls.rotateSpeed =
        settings?.orbitSensitivity ?? 1.0;
}

// Translate camera and orbit target together

function updateCameraMovement(deltaTime) {

    if (isProjectionCapture) {
        return;
    }

    let forward = horizontalInput.y;
    let right = horizontalInput.x;
    let up = verticalInput.y;

    if (pressedKeys.has("KeyW")) {
        forward += 1;
    }

    if (pressedKeys.has("KeyS")) {
        forward -= 1;
    }

    if (pressedKeys.has("KeyA")) {
        right -= 1;
    }

    if (pressedKeys.has("KeyD")) {
        right += 1;
    }

    if (pressedKeys.has("Space")) {
        up += 1;
    }

    if (
        pressedKeys.has("ShiftLeft") ||
        pressedKeys.has("ShiftRight")
    ) {
        up -= 1;
    }

    forward = THREE.MathUtils.clamp(forward, -1, 1);
    right = THREE.MathUtils.clamp(right, -1, 1);
    up = THREE.MathUtils.clamp(up, -1, 1);

    if (forward === 0 && right === 0 && up === 0) {
        return;
    }

    // Get the horizontal viewing direction.

    camera.getWorldDirection(cameraDirection);

    cameraDirection.y = 0;

    if (cameraDirection.lengthSq() > 0.000001) {

        movementForward
            .copy(cameraDirection)
            .normalize();
    }

    // Calculate the horizontal right direction.

    movementRight
        .crossVectors(movementForward, worldUp)
        .normalize();

    // Combine movement directions.

    movementDirection.set(0, 0, 0);

    movementDirection.addScaledVector(
        movementForward,
        forward
    );

    movementDirection.addScaledVector(
        movementRight,
        right
    );

    movementDirection.addScaledVector(
        worldUp,
        up
    );

    // Prevent diagonal movement from being faster.

    if (movementDirection.lengthSq() > 1) {
        movementDirection.normalize();
    }

    const speed =
        baseMoveSpeed * moveSensitivity;

    movementDirection.multiplyScalar(
        speed * deltaTime
    );

    // Move both camera and target.

    camera.position.add(movementDirection);

    controls.target.add(movementDirection);
}

// Joystick movement

function bindJoystick(id, input, verticalOnly = false) {
    const joystick = document.getElementById(id);

    const knob = joystick.querySelector(".joystickKnob");

    let activePointer = null;

    function updateJoystick(event) {
        const rect = joystick.getBoundingClientRect();

        const centerX = rect.left + rect.width / 2;
        const centerY = rect.top + rect.height / 2;

        const radius = (rect.height - knob.offsetHeight) / 2;

        if (radius <= 0) {
            return;
        }

        let x = event.clientX - centerX;
        let y = event.clientY - centerY;

        if (verticalOnly) {
            x = 0;
        }

        const distance = Math.hypot(x, y);

        if (distance > radius) {
            x = x / distance * radius;
            y = y / distance * radius;
        }

        input.x = x / radius;
        input.y = -y / radius;

        knob.style.transform =
            `translate(-50%, -50%) translate(${x}px, ${y}px)`;
    }

    function resetJoystick() {
        const pointerId = activePointer;

        activePointer = null;

        input.x = 0;
        input.y = 0;

        knob.style.transform = "translate(-50%, -50%)";

        if (pointerId !== null &&
            joystick.hasPointerCapture(pointerId)) {
            joystick.releasePointerCapture(pointerId);
        }
    }

    joystick.addEventListener
    ("pointerdown", event => {
            if (activePointer !== null) {
                return;
            }

            if (event.pointerType === "mouse" &&
                event.button !== 0) {
                return;
            }

            event.preventDefault();
            event.stopPropagation();

            activePointer = event.pointerId;

            joystick.setPointerCapture(event.pointerId);

            updateJoystick(event);
        }
    );

    joystick.addEventListener
    ("pointermove", event => {
            if (event.pointerId !== activePointer) {
                return;
            }

            event.preventDefault();

            updateJoystick(event);
        }
    );

    joystick.addEventListener
    ("pointerup", event => {
            if (event.pointerId === activePointer) {
                resetJoystick();
            }
        }
    );

    joystick.addEventListener
    ("pointercancel", event => {
            if (event.pointerId === activePointer) {
                resetJoystick();
            }
        }
    );

    joystick.addEventListener
    ("lostpointercapture", event => {
            if (event.pointerId === activePointer) {
                resetJoystick();
            }
        }
    );

    window.addEventListener
    ("blur", resetJoystick);

    document.addEventListener
    ("visibilitychange", () => {
            if (document.hidden) {
                resetJoystick();
            }
        }
    );
}

// Map projection

function sendProjectionRequest(action, projectionValue = null, stationName = "") {

    if (viewerMode !== "MapProjection") {
        return;
    }

    window.HybridWebView.SendRawMessage(
        JSON.stringify({
            action,
            projectionValue,
            stationName
        })
    );
}

function updateProjectionControls() {

    if (viewerMode !== "MapProjection" ||
        !currentData) {
        return;
    }

    const settings =
        currentData.projectionSettings;

    const regularLegs =
        currentData.legs.filter(
            leg => !leg.isWallShot
        );

    const allOriginal = regularLegs.every(
        leg => leg.compassOverride == null
    );

    const allZero = regularLegs.every(
        leg => leg.compassOverride === 0
    );

    const allReverse = regularLegs.every(
        leg => leg.compassOverride === 180
    );

    document.getElementById(
        "projectionCompassReset"
    ).classList.toggle(
        "projectionActive",
        allOriginal
    );

    document.getElementById(
        "projectionCompassZero"
    ).classList.toggle(
        "projectionActive",
        allZero
    );

    document.getElementById(
        "projectionCompassReverse"
    ).classList.toggle(
        "projectionActive",
        allReverse
    );

    document.getElementById(
        "projectionInclinationReset"
    ).classList.toggle(
        "projectionActive",
        !settings.inclinationFlattened
    );

    document.getElementById(
        "projectionInclinationZero"
    ).classList.toggle(
        "projectionActive",
        settings.inclinationFlattened
    );
}

function updateProjectionStationControls(station) {

    projectionStationControls.hidden = true;

    if (viewerMode !== "MapProjection") {
        return;
    }

    const leg = currentData.legs.find(
        leg =>
            leg.to === station.name &&
            !leg.isWallShot
    );

    if (!leg) {
        return;
    }

    selectionDetails.textContent +=
        "\nOriginal compass: " +
        formatNumber(leg.originalCompass) +
        "°" +
        "\nCurrent compass: " +
        formatNumber(leg.compass) +
        "°";

    projectionStationCompass.value =
        leg.compassOverride == null
            ? "original"
            : String(leg.compassOverride);

    projectionFlipControls.hidden =
        !currentData.projectionSettings
            .compassFlattened;

    projectionStationControls.hidden = false;
}

function fitProjectionCamera() {

    const bounds = new THREE.Box3();

    const vertices =
        currentData.wallMesh?.vertices ?? [];

    for (let i = 0; i < vertices.length; i += 3) {

        bounds.expandByPoint(
            new THREE.Vector3(
                vertices[i],
                vertices[i + 1],
                vertices[i + 2]
            )
        );
    }

    for (const anchor of currentData.anchors ?? []) {

        bounds.expandByPoint(
            new THREE.Vector3(
                anchor.x,
                anchor.y,
                anchor.z
            )
        );
    }

    if (bounds.isEmpty()) {

        for (const station of currentData.stations) {

            if (!station.isWallShot) {

                bounds.expandByPoint(
                    position(station)
                );
            }
        }
    }

    const sphere = bounds.getBoundingSphere(
        new THREE.Sphere()
    );

    projectionTarget.copy(sphere.center);

    projectionRadius = Math.max(
        sphere.radius,
        0.1
    );

    projectionHalfSize =
        projectionRadius * 1.15;

    projectionCamera.near = 0.01;

    projectionCamera.far =
        projectionRadius * 6 + 10;

    projectionCamera.zoom = 1;

    resizeProjectionCamera();
}

function resizeProjectionCamera() {

    const aspect =
        window.innerWidth /
        Math.max(window.innerHeight, 1);

    const halfWidth =
        aspect >= 1
            ? projectionHalfSize * aspect
            : projectionHalfSize;

    const halfHeight =
        aspect >= 1
            ? projectionHalfSize
            : projectionHalfSize / aspect;

    projectionCamera.left = -halfWidth;

    projectionCamera.right = halfWidth;

    projectionCamera.top = halfHeight;

    projectionCamera.bottom = -halfHeight;

    projectionCamera.updateProjectionMatrix();
}

function updateProjectionCamera() {

    const distance =
        projectionRadius * 3 + 1;

    const flattened =
        currentData.projectionSettings
            .compassFlattened;

    if (projectionTopDown && !flattened) {

        projectionCamera.position.set(
            projectionTarget.x,
            projectionTarget.y + distance,
            projectionTarget.z
        );

        // Keep north at the top of the drawing.

        projectionCamera.up.set(0, 0, -1);

        projectionViewStatus.textContent =
            "Top-down view";

    } else {

        projectionCamera.position.set(
            projectionTarget.x +
            Math.cos(projectionAngle) * distance,

            projectionTarget.y,

            projectionTarget.z +
            Math.sin(projectionAngle) * distance
        );

        projectionCamera.up.set(0, 1, 0);

        if (flattened) {

            projectionViewStatus.textContent =
                Math.cos(projectionAngle) > 0
                    ? "Front view"
                    : "Back view";

        } else {

            projectionViewStatus.textContent =
                "Horizontal view";
        }
    }

    projectionCamera.lookAt(projectionTarget);

    projectionCamera.updateMatrixWorld(true);
}

function enterProjectionCapture() {

    if (viewerMode !== "MapProjection" ||
        !currentData ||
        isProjectionCapture) {

        return;
    }

    clearSelection();

    pointerStart = null;

    projectionDrag = null;

    pressedKeys.clear();

    horizontalInput.x = 0;
    horizontalInput.y = 0;

    verticalInput.x = 0;
    verticalInput.y = 0;

    projectionVisibility = {

        walls: wallGroup.visible,

        wireframe: wireframeGroup.visible,

        stations: stationGroup.visible,

        centerline: centerlineGroup.visible,

        wallShots: wallShotGroup.visible,

        lrud: lrudGroup.visible,

        anchors: anchorGroup.visible,

        opacity: Number(
            document.getElementById(
                "wallOpacity"
            ).value
        )
    };

    isProjectionCapture = true;

    controls.enabled = false;

    document.getElementById(
        "movementControls"
    ).style.display = "none";

    projectionControls.hidden = true;

    createProjectionButton.hidden = true;

    projectionCaptureActions.hidden = false;

    projectionViewStatus.hidden = false;

    document.getElementById(
        "resetCamera"
    ).hidden = true;

    // Disable normal geometry controls.

    document.getElementById(
        "visibilityControls"
    ).style.display = "none";

    // Display cave walls and anchor endpoints.

    wallGroup.visible = true;

    wireframeGroup.visible = false;

    stationGroup.visible = false;

    centerlineGroup.visible = false;

    wallShotGroup.visible = false;

    lrudGroup.visible = false;

    anchorGroup.visible = true;

    for (const object of anchorGroup.children) {

        object.visible = !object.isLine;
    }

    anchorMaterial.depthTest = false;

    anchorMaterial.depthWrite = false;

    for (const object of anchorGroup.children) {

        if (object.isMesh) {
            object.renderOrder = 10;
        }
    }

    setWallOpacity(100);

    const flattened =
        currentData.projectionSettings
            .compassFlattened;

    projectionTopDown = false;

    if (flattened) {

        projectionAngle = 0;

    } else {

        const offset =
            camera.position.clone()
                .sub(controls.target);

        projectionAngle = Math.atan2(
            offset.z,
            offset.x
        );
    }

    fitProjectionCamera();

    updateProjectionCamera();
}

function exitProjectionCapture() {

    if (!isProjectionCapture ||
        isSavingProjection) {

        return;
    }

    isProjectionCapture = false;

    projectionDrag = null;

    pointerStart = null;

    controls.enabled = true;

    document.getElementById(
        "movementControls"
    ).style.display = "flex";

    projectionControls.hidden = false;

    createProjectionButton.hidden = false;

    projectionCaptureActions.hidden = true;

    projectionViewStatus.hidden = true;

    document.getElementById(
        "resetCamera"
    ).hidden = true;

    document.getElementById(
        "visibilityControls"
    ).style.display = "";

    setControlAvailable("showLrud", false);

    if (projectionVisibility) {

        wallGroup.visible =
            projectionVisibility.walls;

        wireframeGroup.visible =
            projectionVisibility.wireframe;

        stationGroup.visible =
            projectionVisibility.stations;

        centerlineGroup.visible =
            projectionVisibility.centerline;

        wallShotGroup.visible =
            projectionVisibility.wallShots;

        lrudGroup.visible =
            projectionVisibility.lrud;

        anchorGroup.visible =
            projectionVisibility.anchors;

        setWallOpacity(
            projectionVisibility.opacity
        );
    }

    for (const object of anchorGroup.children) {

        object.visible = true;

        object.renderOrder = 0;
    }

    anchorMaterial.depthTest = true;

    anchorMaterial.depthWrite = true;

    projectionVisibility = null;
}

function startProjectionDrag(event) {

    if (!isProjectionCapture ||
        !event.isPrimary ||
        event.button !== 0) {

        return;
    }

    projectionDrag = {

        pointerId: event.pointerId,

        startX: event.clientX,

        startY: event.clientY,

        lastX: event.clientX,

        switched: false
    };

    renderer.domElement.setPointerCapture(
        event.pointerId
    );
}

function moveProjectionDrag(event) {

    if (!isProjectionCapture ||
        !projectionDrag ||
        event.pointerId !==
        projectionDrag.pointerId) {

        return;
    }

    const totalX =
        event.clientX - projectionDrag.startX;

    const totalY =
        event.clientY - projectionDrag.startY;

    const deltaX =
        event.clientX - projectionDrag.lastX;

    projectionDrag.lastX = event.clientX;

    const flattened =
        currentData.projectionSettings
            .compassFlattened;

    const threshold = 35;

    if (flattened) {

        if (!projectionDrag.switched &&
            Math.abs(totalX) >= threshold) {

            projectionAngle =
                Math.cos(projectionAngle) > 0
                    ? Math.PI
                    : 0;

            projectionDrag.switched = true;
        }

    } else {

        const verticalDrag =
            Math.abs(totalY) >
            Math.abs(totalX);

        if (verticalDrag &&
            Math.abs(totalY) >= threshold &&
            !projectionDrag.switched) {

            projectionTopDown = totalY < 0;

            projectionDrag.switched = true;

        } else if (!verticalDrag &&
            !projectionTopDown &&
            !projectionDrag.switched) {

            projectionAngle -= deltaX * 0.008;
        }
    }

    updateProjectionCamera();
}

function endProjectionDrag(event) {

    if (!projectionDrag ||
        event.pointerId !==
        projectionDrag.pointerId) {

        return;
    }

    projectionDrag = null;

    if (renderer.domElement.hasPointerCapture(
        event.pointerId)) {

        renderer.domElement.releasePointerCapture(
            event.pointerId
        );
    }
}

function finishProjectionSave() {

    isSavingProjection = false;

    snapProjectionButton.disabled = false;

    snapProjectionButton.textContent = "Snap";
}
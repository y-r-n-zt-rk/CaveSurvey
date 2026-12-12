import * as THREE from "three";
import {OrbitControls} from "./three/OrbitControls.js";

const status = document.getElementById("status");

// Scene
const scene = new THREE.Scene();
scene.background = new THREE.Color(0x202020);

// Camera
const camera = new THREE.PerspectiveCamera(
    45,
    window.innerWidth / window.innerHeight,
    0.01,
    10000
);
camera.position.set(10, 10, 10);

// Renderer
const renderer = new THREE.WebGLRenderer({
    antialias: true
});
renderer.setPixelRatio(window.devicePixelRatio);
renderer.setSize(window.innerWidth, window.innerHeight);
document.body.appendChild(renderer.domElement);

// Camera controls
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableRotate = true;
controls.enableZoom = true;
controls.enablePan = true;
controls.enableDamping = true;

// Camera movement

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

const horizontalInput = {
    x: 0,
    y: 0
};

const verticalInput = {
    x: 0,
    y: 0
};

const movementForward = new THREE.Vector3(0, 0, -1);
const movementRight = new THREE.Vector3();
const movementDirection = new THREE.Vector3();
const cameraDirection = new THREE.Vector3();
const worldUp = new THREE.Vector3(0, 1, 0);

let previousFrameTime = null;

function applyCameraSettings(settings) {

    moveSensitivity =
        settings?.moveSensitivity ?? 1.0;

    controls.panSpeed = moveSensitivity;

    controls.rotateSpeed =
        settings?.orbitSensitivity ?? 1.0;
}

let viewerMode = "Overview";

let permissions = {
    canEditCave: false,
    canEditAnchors: false
};

//raycast materials

let currentData = null;

let selectedObject = null;

const raycaster = new THREE.Raycaster();

const pointer = new THREE.Vector2();

raycaster.params.Line.threshold = 0.08;

let pointerStart = null;

const highlightedObjects = new Map();

const selectionPanel =
    document.getElementById("selectionPanel");

const selectionTitle =
    document.getElementById("selectionTitle");

const selectionDetails =
    document.getElementById("selectionDetails");

const lrudSelection =
    document.getElementById("lrudSelection");

const editSelection =
    document.getElementById("editSelection");

const lrudEditor =
    document.getElementById("lrudEditor");

const lrudDistance =
    document.getElementById("lrudDistance");

const lrudEditorError =
    document.getElementById("lrudEditorError");

const confirmLrudEdit =
    document.getElementById("confirmLrudEdit");

const cancelLrudEdit =
    document.getElementById("cancelLrudEdit");

const wallShotEditor =
    document.getElementById("wallShotEditor");

const wallShotDistance =
    document.getElementById("wallShotDistance");

const wallShotCompass =
    document.getElementById("wallShotCompass");

const wallShotInclination =
    document.getElementById("wallShotInclination");

const wallShotEditorError =
    document.getElementById("wallShotEditorError");

const confirmWallShotEdit =
    document.getElementById("confirmWallShotEdit");

const cancelWallShotEdit =
    document.getElementById("cancelWallShotEdit");

const addWallShot =
    document.getElementById("addWallShot");

const deleteWallShot =
    document.getElementById("deleteWallShot");

const wallShotNameField =
    document.getElementById("wallShotNameField");

const wallShotName =
    document.getElementById("wallShotName");

const wallShotNotesField =
    document.getElementById("wallShotNotesField");

const wallShotNotes =
    document.getElementById("wallShotNotes");

let wallShotEditorMode = "edit";

// Lighting
const ambientLight = new THREE.AmbientLight(0xffffff, 0.8);
scene.add(ambientLight);

const directionalLight = new THREE.DirectionalLight(0xffffff, 2);
directionalLight.position.set(5, 10, 7);
scene.add(directionalLight);

const fillLight = new THREE.DirectionalLight(0xffffff, 0.7);
fillLight.position.set(-5, -3, -5);
scene.add(fillLight);

// Object groups
const stationGroup = new THREE.Group();
const centerlineGroup = new THREE.Group();
const wallShotGroup = new THREE.Group();
const lrudGroup = new THREE.Group();
const wallGroup = new THREE.Group();
const wireframeGroup = new THREE.Group();

scene.add(stationGroup);
scene.add(centerlineGroup);
scene.add(wallShotGroup);
scene.add(lrudGroup);
scene.add(wallGroup);
scene.add(wireframeGroup);

wireframeGroup.visible = false;

// Wall material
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

const wireframeMaterial = new THREE.LineBasicMaterial({
    color: 0x555555
});

// Station and survey materials
const stationMaterial = new THREE.MeshBasicMaterial({
    color: 0xffffff
});

const centerlineMaterial = new THREE.LineBasicMaterial({
    color: 0x55aaff
});

const wallShotMaterial = new THREE.LineBasicMaterial({
    color: 0xffaa33
});

const wallStationMaterial = new THREE.MeshBasicMaterial({
    color: 0xffaa33
});

// LRUD materials
const lrudColors = {
    L: 0xe9ae45,
    R: 0xc88cf0,
    U: 0x55cc88,
    D: 0xee6666
};

const lrudMaterials = {};
const lrudEndpointMaterials = {};

for (const direction of ["L", "R", "U", "D"]) {
    lrudMaterials[direction] = new THREE.LineBasicMaterial({
        color: lrudColors[direction]
    });

    lrudEndpointMaterials[direction] = new THREE.MeshBasicMaterial({
        color: lrudColors[direction]
    });
}

const stationGeometry = new THREE.SphereGeometry(0.07, 8, 8);
const endpointGeometry = new THREE.SphereGeometry(0.04, 8, 8);

// Convert station coordinates.
function position(station) {
    return new THREE.Vector3(station.x, station.y, station.z);
}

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

    clearGroup(stationGroup);
    clearGroup(centerlineGroup);
    clearGroup(wallShotGroup);
    clearGroup(lrudGroup);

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

    // Cave walls
    drawWalls(data.wallMesh);

    if (!preserveView) {

        fitCamera(data.stations, data.lrudVectors);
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

// Fit the cave in the camera.
function fitCamera(stations, lrudVectors) {
    if (stations.length === 0) {
        return;
    }

    const points = stations.map(position);

    for (const vector of lrudVectors) {
        points.push(new THREE.Vector3(vector.endX, vector.endY, vector.endZ));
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

    wallShotNameField.hidden = true;

    wallShotNotesField.hidden = true;

    wallShotEditorMode = "edit";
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
        lrudGroup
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

function selectObject(selection) {

    if (
        viewerMode !== "CaveEditor" &&
        selection.type !== "station"
    ) {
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

            lrudSelection.hidden =
                viewerMode !== "CaveEditor";

            addWallShot.hidden = !permissions.canEditCave;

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

        default:
            return;
    }

    selectionPanel.hidden = false;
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

        closeLrudEditor();

    } catch (error) {

        lrudEditorError.textContent = error.message;
    }
}

function suggestWallShotName(stationName) {

    const usedNames = new Set(
        currentData.stations.map(
            station => station.name.toLowerCase()
        )
    );

    let name = stationName + "ws";

    let index = 2;

    while (usedNames.has(name.toLowerCase())) {

        name = stationName + "ws" + index;

        index++;
    }

    return name;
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
        suggestWallShotName(stationName);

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

        closeWallShotEditor();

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

//raycasting

function pickObject(clientX, clientY) {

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

    const intersections =
        raycaster.intersectObjects(candidates, false);

    if (intersections.length === 0) {

        clearSelection();
        return;
    }

    selectObject(intersections[0].object.userData);
}

// Pointer selection
function pointerDistance(event) 
{
    return Math.hypot(
        event.clientX - pointerStart.x,
        event.clientY - pointerStart.y
    );
}

renderer.domElement.addEventListener
(
    "pointerdown", event => 
    {
        if (!event.isPrimary) 
        {
            pointerStart = null;
            return;
        }
        
        if (event.button !== 0) 
        {
            return;
        }

        pointerStart = 
            {
                x: event.clientX,
                y: event.clientY,
                id: event.pointerId
            };
    }
);

renderer.domElement.addEventListener("pointermove", event => {
    if (!pointerStart || pointerStart.id !== event.pointerId) {
        return;
    }

    if (pointerDistance(event) > 5) {
        pointerStart = null;
    }
});

renderer.domElement.addEventListener("pointerup", event => {
    if (!pointerStart || pointerStart.id !== event.pointerId) {
        return;
    }

    const distance = pointerDistance(event);

    pointerStart = null;

    if (distance <= 5) {
        pickObject(event.clientX, event.clientY);
    }
});

renderer.domElement.addEventListener("pointercancel", () => {
    pointerStart = null;
});

document.getElementById("clearSelection")
    .addEventListener("click", clearSelection);

for (const button of
    lrudSelection.querySelectorAll("button")) {

    button.addEventListener("click", () => {

        selectLrudDirection(
            button.dataset.direction
        );
    });
}

editSelection.addEventListener("click", () => {

    switch (selectedObject?.type) {

        case "lrud":
            openLrudEditor();
            break;

        case "wallShot":
            openWallShotEditor();
            break;
    }
});

confirmLrudEdit.addEventListener(
    "click",
    submitLrudEdit
);

cancelLrudEdit.addEventListener(
    "click",
    closeLrudEditor
);

lrudDistance.addEventListener("keydown", event => {

    if (event.key === "Enter") {

        event.preventDefault();

        submitLrudEdit();

    } else if (event.key === "Escape") {

        event.preventDefault();

        closeLrudEditor();
    }
});

confirmWallShotEdit.addEventListener(
    "click",
    submitWallShotEdit
);

cancelWallShotEdit.addEventListener(
    "click",
    closeWallShotEditor
);

addWallShot.addEventListener(
    "click",
    openAddWallShotEditor
);

deleteWallShot.addEventListener(
    "click",
    requestDeleteWallShot
);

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

bindVisibility("showWalls", wallGroup);
bindVisibility("showWireframe", wireframeGroup);
bindVisibility("showStations", stationGroup);
bindVisibility("showCenterline", centerlineGroup);
bindVisibility("showWallShots", wallShotGroup);
bindVisibility("showLrud", lrudGroup);

// Wall opacity
const opacitySlider = document.getElementById("wallOpacity");

opacitySlider.addEventListener("input", () => {
    const opacity = Number(opacitySlider.value) / 100;

    wallMaterial.opacity = opacity;
    wallMaterial.transparent = opacity < 1;
    wallMaterial.depthWrite = opacity === 1;
    wallMaterial.needsUpdate = true;

    document.getElementById("opacityValue").textContent = opacitySlider.value + "%";
});

function setWallOpacity(value) {
    opacitySlider.value = value;
    opacitySlider.dispatchEvent(new Event("input"));
}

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

    const allowWallShots = isCaveEditor || isOverview;

    setVisibility("showWalls", true);
    setVisibility("showWireframe", false);
    setVisibility("showStations", true);
    setVisibility("showCenterline", true);

    setVisibility("showWallShots", allowWallShots);
    setVisibility("showLrud", isCaveEditor);

    setControlAvailable("showWallShots", allowWallShots);
    setControlAvailable("showLrud", isCaveEditor);

    setWallOpacity(30);

    const legend = document.getElementById("legend");

    if (legend) {
        legend.style.display = isCaveEditor ? "" : "none";
    }
}

function setControlAvailable(id, available) {

    const checkbox = document.getElementById(id);

    checkbox.disabled = !available;

    const label = checkbox.closest("label");

    if (label) {
        label.style.display = available ? "" : "none";
    }
}

// Keyboard movement

window.addEventListener("keydown", event => {

    if (!movementKeys.has(event.code)) {
        return;
    }

    if (
        event.target instanceof HTMLElement &&
        event.target.matches(
            "input, textarea, select, button, [contenteditable]"
        )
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

// Joystick movement

function bindJoystick(id, input, verticalOnly = false) {

    const joystick = document.getElementById(id);

    const knob =
        joystick.querySelector(".joystickKnob");

    let activePointer = null;

    function updateJoystick(event) {

        const rect =
            joystick.getBoundingClientRect();

        const centerX =
            rect.left + rect.width / 2;

        const centerY =
            rect.top + rect.height / 2;

        const radius =
            (rect.height - knob.offsetHeight) / 2;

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

        knob.style.transform =
            "translate(-50%, -50%)";

        if (
            pointerId !== null &&
            joystick.hasPointerCapture(pointerId)
        ) {
            joystick.releasePointerCapture(pointerId);
        }
    }

    joystick.addEventListener("pointerdown", event => {

        if (activePointer !== null) {
            return;
        }

        if (
            event.pointerType === "mouse" &&
            event.button !== 0
        ) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();

        activePointer = event.pointerId;

        joystick.setPointerCapture(event.pointerId);

        updateJoystick(event);
    });

    joystick.addEventListener("pointermove", event => {

        if (event.pointerId !== activePointer) {
            return;
        }

        event.preventDefault();

        updateJoystick(event);
    });

    joystick.addEventListener("pointerup", event => {

        if (event.pointerId === activePointer) {
            resetJoystick();
        }
    });

    joystick.addEventListener("pointercancel", event => {

        if (event.pointerId === activePointer) {
            resetJoystick();
        }
    });

    joystick.addEventListener("lostpointercapture", event => {

        if (event.pointerId === activePointer) {
            resetJoystick();
        }
    });

    window.addEventListener("blur", resetJoystick);

    document.addEventListener("visibilitychange", () => {

        if (document.hidden) {
            resetJoystick();
        }
    });
}

bindJoystick(
    "horizontalJoystick",
    horizontalInput
);

bindJoystick(
    "verticalJoystick",
    verticalInput,
    true
);

// Translate camera and orbit target together

function updateCameraMovement(deltaTime) {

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

// Reset camera
document.getElementById("resetCamera").addEventListener("click", () => {
    controls.reset();
});

// Receive geometry from C#.
window.addEventListener(
    "HybridWebViewMessageReceived",
    event => {

        try {

            const data =
                JSON.parse(event.detail.message);

            const isFirstLoad =
                currentData === null;

            if (isFirstLoad) {

                applyCameraSettings(data.cameraSettings);

                configureViewer(
                    data.viewerMode,
                    data.permissions
                );
            }

            drawCave(data, !isFirstLoad);

        } catch (error) {

            status.textContent =
                "ERROR:\n" + error.message;
        }
    }
);

// Window resizing
window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
});

// Rendering loop
renderer.setAnimationLoop(time => {

    const deltaTime = previousFrameTime === null
        ? 0
        : Math.min(
            (time - previousFrameTime) / 1000,
            0.05
        );

    previousFrameTime = time;

    updateCameraMovement(deltaTime);

    controls.update();

    renderer.render(scene, camera);
});

// Request survey data from C#.
try {
    status.textContent = "Requesting survey data...";
    window.HybridWebView.SendRawMessage("ready");
} catch (error) {
    status.textContent = "Communication error:\n" + error.message;
}
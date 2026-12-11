import * as THREE from "three";
import { OrbitControls } from "./three/OrbitControls.js";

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

function applyCameraSettings(settings) {
    controls.panSpeed = settings?.moveSensitivity ?? 1.0;
    controls.rotateSpeed = settings?.orbitSensitivity ?? 1.0;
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
function drawCave(data) {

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

        const geometry =
            new THREE.BufferGeometry().setFromPoints(points);

        const material =
            leg.isWallShot
                ? wallShotMaterial
                : centerlineMaterial;

        const line = new THREE.Line(geometry, material);

        if (leg.isWallShot) {

            line.userData = {
                type: "wallShot",
                data: to
            };

            wallShotGroup.add(line);

        } else {

            line.userData = {
                type: "station",
                data: to
            };

            centerlineGroup.add(line);
        }
    }

    // LRUD vectors
    for (const vector of data.lrudVectors) {
        drawLrudVector(vector);
    }

    // Cave walls
    drawWalls(data.wallMesh);

    fitCamera(data.stations, data.lrudVectors);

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
        outgoingStations: outgoingStations,
        wallShots: wallShots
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

            let details =
                "X: " + formatNumber(data.x) + " m\n" +
                "Y: " + formatNumber(data.y) + " m\n" +
                "Z: " + formatNumber(data.z) + " m\n\n" +

                "From: " +
                (connections.from ?? "Entrance") + "\n" +

                "Outgoing stations: " +
                (connections.outgoingStations.join(", ") ||
                    "None") + "\n" +

                "Wall shots: " +
                (connections.wallShots.join(", ") ||
                    "None") + "\n\n";

            if (viewerMode === "CaveEditor") {

                details +=
                    "L: " + formatDistance(data.l) + "\n" +
                    "R: " + formatDistance(data.r) + "\n" +
                    "U: " + formatDistance(data.u) + "\n" +
                    "D: " + formatDistance(data.d) + "\n\n";
            }

            details += "Notes: " + (data.notes || "—");

            selectionDetails.textContent = details;

            lrudSelection.hidden =
                viewerMode !== "CaveEditor";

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
                (incomingLeg?.from ?? "—") + "\n\n" +

                "X: " + formatNumber(data.x) + " m\n" +
                "Y: " + formatNumber(data.y) + " m\n" +
                "Z: " + formatNumber(data.z) + " m\n\n" +

                "Notes: " + (data.notes || "—");

            break;
        }

        default:

            clearSelection();
            return;
    }

    selectionPanel.hidden = false;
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

renderer.domElement.addEventListener(
    "pointerdown",
    event => {

        if (!event.isPrimary || event.button !== 0)
            return;

        pointerStart = {
            x: event.clientX,
            y: event.clientY,
            id: event.pointerId
        };
    }
);

renderer.domElement.addEventListener(
    "pointerup",
    event => {

        if (!pointerStart ||
            pointerStart.id !== event.pointerId) {

            return;
        }

        const distance = Math.hypot(
            event.clientX - pointerStart.x,
            event.clientY - pointerStart.y
        );

        pointerStart = null;

        if (distance <= 5) {

            pickObject(
                event.clientX,
                event.clientY
            );
        }
    }
);

//pointer for selecting

renderer.domElement.addEventListener(
    "pointercancel",
    () => {
        pointerStart = null;
    }
);

renderer.domElement.addEventListener(
    "pointermove",
    event => {

        if (!pointerStart ||
            pointerStart.id !== event.pointerId)
            return;

        const distance = Math.hypot(
            event.clientX - pointerStart.x,
            event.clientY - pointerStart.y
        );

        if (distance > 5)
            pointerStart = null;
    }
);

renderer.domElement.addEventListener(
    "pointerdown",
    event => {

        if (!event.isPrimary)
            pointerStart = null;
    }
);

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

    setVisibility("showWalls", true);
    setVisibility("showWireframe", false);
    setVisibility("showStations", true);
    setVisibility("showCenterline", true);

    setVisibility("showWallShots", isCaveEditor);
    setVisibility("showLrud", isCaveEditor);

    setControlAvailable("showWallShots", isCaveEditor);
    setControlAvailable("showLrud", isCaveEditor);

    setWallOpacity(isCaveEditor ? 30 : 100);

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

// Reset camera
document.getElementById("resetCamera").addEventListener("click", () => {
    controls.reset();
});

// Receive geometry from C#.
window.addEventListener("HybridWebViewMessageReceived", (event) => {
    try {
        const data = JSON.parse(event.detail.message);

        applyCameraSettings(data.cameraSettings);
        configureViewer(data.viewerMode, data.permissions);
        drawCave(data);
    } catch (error) {
        status.textContent = "ERROR:\n" + error.message;
    }
});

// Window resizing
window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
});

// Rendering loop
renderer.setAnimationLoop(() => {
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
import * as THREE from "three";

const coordinatePrecision = 1000000;

function roundCoordinate(value) {

    return Math.round(
        value * coordinatePrecision
    ) / coordinatePrecision;
}

function projectPoint(x, y, z, camera) {

    const point = new THREE.Vector3(x, y, z);

    point.applyMatrix4(
        camera.matrixWorldInverse
    );

    return [
        roundCoordinate(point.x),
        roundCoordinate(-point.y)
    ];
}

function triangleArea(a, b, c) {

    return Math.abs(

        (b[0] - a[0]) * (c[1] - a[1]) -

        (b[1] - a[1]) * (c[0] - a[0])

    ) / 2;
}

function projectTriangles(mesh, camera) {

    const vertices = mesh.vertices;

    const indices = mesh.indices;

    const projectedVertices = [];

    for (let i = 0; i < vertices.length; i += 3) {

        projectedVertices.push(

            projectPoint(
                vertices[i],
                vertices[i + 1],
                vertices[i + 2],
                camera
            )
        );
    }

    const polygons = [];

    for (let i = 0; i < indices.length; i += 3) {

        const a =
            projectedVertices[indices[i]];

        const b =
            projectedVertices[indices[i + 1]];

        const c =
            projectedVertices[indices[i + 2]];

        if (!a || !b || !c) {

            throw new Error(
                "Invalid wall mesh indices."
            );
        }

        if (triangleArea(a, b, c) < 1e-12) {

            continue;
        }

        polygons.push([
            [a, b, c, a]
        ]);
    }

    return polygons;
}

function unionPolygons(polygons) {

    const clipping = window.polygonClipping;

    if (!clipping) {

        throw new Error(
            "Polygon clipping library is not loaded."
        );
    }

    if (polygons.length === 0) {

        return [];
    }

    const batchSize = 64;

    let batches = [];

    for (
        let i = 0;
        i < polygons.length;
        i += batchSize
    ) {

        const batch = polygons.slice(
            i,
            i + batchSize
        );

        batches.push(
            clipping.union(...batch)
        );
    }

    while (batches.length > 1) {

        const nextBatches = [];

        for (
            let i = 0;
            i < batches.length;
            i += batchSize
        ) {

            nextBatches.push(

                clipping.union(

                    ...batches.slice(
                        i,
                        i + batchSize
                    )
                )
            );
        }

        batches = nextBatches;
    }

    return batches[0];
}

function extractExteriorContours(multiPolygon) {

    return multiPolygon

        .filter(polygon => polygon.length > 0)

        .map(polygon => polygon[0])

        .filter(ring => ring.length >= 4);
}

function projectAnchors(anchors, camera) {

    return anchors.map(anchor =>

        projectPoint(
            anchor.x,
            anchor.y,
            anchor.z,
            camera
        )
    );
}

function calculateBounds(contours, anchors) {

    let minX = Infinity;

    let minY = Infinity;

    let maxX = -Infinity;

    let maxY = -Infinity;

    function includePoint(point) {

        minX = Math.min(minX, point[0]);

        minY = Math.min(minY, point[1]);

        maxX = Math.max(maxX, point[0]);

        maxY = Math.max(maxY, point[1]);
    }

    for (const contour of contours) {

        for (const point of contour) {

            includePoint(point);
        }
    }

    for (const anchor of anchors) {

        includePoint(anchor);
    }

    if (!Number.isFinite(minX)) {

        throw new Error(
            "There is no geometry to project."
        );
    }

    return {
        minX,
        minY,
        maxX,
        maxY
    };
}

function formatNumber(value) {

    return String(
        Number(value.toFixed(4))
    );
}

function createSvg(contours, anchors) {

    const bounds = calculateBounds(
        contours,
        anchors
    );

    const width = Math.max(
        bounds.maxX - bounds.minX,
        0.000001
    );

    const height = Math.max(
        bounds.maxY - bounds.minY,
        0.000001
    );

    const scale = 1000 / Math.max(
        width,
        height
    );

    const padding = 20;

    const svgWidth =
        width * scale + padding * 2;

    const svgHeight =
        height * scale + padding * 2;

    function convertPoint(point) {

        return [

            formatNumber(
                (point[0] - bounds.minX) *
                scale + padding
            ),

            formatNumber(
                (point[1] - bounds.minY) *
                scale + padding
            )
        ];
    }

    const lines = [];

    lines.push(

        `<svg xmlns="http://www.w3.org/2000/svg" ` +

        `width="${formatNumber(svgWidth)}" ` +

        `height="${formatNumber(svgHeight)}" ` +

        `viewBox="0 0 ` +

        `${formatNumber(svgWidth)} ` +

        `${formatNumber(svgHeight)}">`
    );

    lines.push(

        '<g id="CaveWalls" ' +

        'fill="none" ' +

        'stroke="black" ' +

        'stroke-width="1.5" ' +

        'stroke-linejoin="round" ' +

        'stroke-linecap="round">'
    );

    for (const contour of contours) {

        const commands = [];

        for (
            let i = 0;
            i < contour.length - 1;
            i++
        ) {

            const [x, y] =
                convertPoint(contour[i]);

            commands.push(

                `${i === 0 ? "M" : "L"} ${x} ${y}`
            );
        }

        commands.push("Z");

        lines.push(

            `<path d="${commands.join(" ")}"/>`
        );
    }

    lines.push("</g>");

    lines.push(

        '<g id="Anchors" ' +

        'fill="black" ' +

        'stroke="none">'
    );

    for (const anchor of anchors) {

        const [x, y] = convertPoint(anchor);

        lines.push(

            `<circle cx="${x}" cy="${y}" r="3"/>`
        );
    }

    lines.push("</g>");

    lines.push("</svg>");

    return lines.join("\n");
}

export function generateProjectionSvg(
    mesh,
    camera,
    anchors = []
) {

    if (!mesh?.vertices || !mesh?.indices) {

        throw new Error(
            "Wall mesh is not available."
        );
    }

    camera.updateMatrixWorld(true);

    const triangles = projectTriangles(
        mesh,
        camera
    );

    const union = unionPolygons(triangles);

    const contours =
        extractExteriorContours(union);

    const projectedAnchors =
        projectAnchors(anchors, camera);

    return createSvg(
        contours,
        projectedAnchors
    );
}
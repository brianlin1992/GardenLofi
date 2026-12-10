
using Exoa.Events;
using ProceduralToolkit;
using ProceduralToolkit.ClipperLib;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exoa.Designer
{
    /// <summary>
    /// Responsible for generating a procedural building, including walls and collision meshes based on room data.
    /// </summary>
    public class ProceduralBuilding : MonoBehaviour
    {
        private List<ProceduralSpace> allRooms;

        public LayerMask layerMask;
        public MeshFilter wallsMf;
        public MeshCollider wallsCol;
        private List<ProceduralRoom.GenericOpening> openings;
        private List<List<Vector2>> roomsContours;
        private List<List<Vector2>> roomsContoursInner;
        private List<List<Vector2>> buildingNormalContour;
        private List<List<Vector2>> buildingContoursOuter;
        private AppController appController;

        /// <summary>
        /// Gets or sets the openings in the building.
        /// </summary>
        public List<ProceduralRoom.GenericOpening> Openings
        {
            get
            {
                return openings;
            }

            set
            {
                openings = value;
            }
        }

        /// <summary>
        /// Gets or sets the inner contours of the rooms.
        /// </summary>
        public List<List<Vector2>> RoomsContoursInner
        {
            get
            {
                return roomsContoursInner;
            }

            set
            {
                roomsContoursInner = value;
            }
        }

        /// <summary>
        /// Gets or sets the outer contours of the building.
        /// </summary>
        public List<List<Vector2>> BuildingContoursOuter { get => buildingContoursOuter; set => buildingContoursOuter = value; }

        /// <summary>
        /// Gets or sets the outer contours of the building (duplicate property).
        /// </summary>
        public List<List<Vector2>> BuildingContoursOuter1 { get => buildingContoursOuter; set => buildingContoursOuter = value; }

        /// <summary>
        /// Gets or sets the contours of the rooms.
        /// </summary>
        public List<List<Vector2>> RoomsContours { get => roomsContours; set => roomsContours = value; }

        /// <summary>
        /// Clears the current building data and optionally clears UI elements.
        /// </summary>
        /// <param name="clearFloorsUI">Indicates whether to clear floor UI elements.</param>
        /// <param name="clearFloorMapUI">Indicates whether to clear floor map UI elements.</param>
        /// <param name="clearScene">Indicates whether to clear the scene.</param>
        public void Clear(bool clearFloorsUI = false, bool clearFloorMapUI = false, bool clearScene = false)
        {
            HDLogger.Log("Procedural Building Clear clearScene:" + clearScene, HDLogger.LogCategory.Building);

            if (!clearScene) return;

            wallsMf.mesh = null;
            roomsContoursInner = null;
            buildingNormalContour = null;
            buildingContoursOuter = null;
            allRooms = new List<ProceduralSpace>();
        }

        /// <summary>
        /// Unsubscribes from events during destruction.
        /// </summary>
        void OnDestroy()
        {
            GameEditorEvents.OnRequestClearAll -= Clear;
        }

        /// <summary>
        /// Initializes the procedural building and sets up event listeners.
        /// </summary>
        void Awake()
        {
            appController = GetComponentInParent<AppController>();
            if (appController == null)
            {
                appController = GameObject.FindObjectOfType<AppController>();
            }
            if (appController.currentState != AppController.States.PlayMode)
            {
                GameEditorEvents.OnRequestClearAll += Clear;
            }
        }

        /// <summary>
        /// Generates the building from the given list of rooms.
        /// </summary>
        /// <param name="allRooms">The list of procedural spaces to generate the building from.</param>
        public void Generate(List<ProceduralSpace> allRooms)
        {
            HDLogger.Log("Procedural Building Generate", HDLogger.LogCategory.Building);
            this.allRooms = allRooms;
            GenerateMergedFloor();
            //GenerateWalls();
            GenerateCollider();
        }

        /// <summary>
        /// Generates the building without parameters, uses existing room data.
        /// </summary>
        public void Generate()
        {
            GenerateMergedFloor();
            //GenerateWalls();
            GenerateCollider();
        }

        /// <summary>
        /// Generates the collider for the building walls based on the mesh.
        /// </summary>
        private void GenerateCollider()
        {
            if (wallsCol != null)
                wallsCol.sharedMesh = wallsMf.sharedMesh;
        }

        /// <summary>
        /// Generates a merged floor based on the current room data.
        /// </summary>
        private void GenerateMergedFloor()
        {
            if (allRooms == null || allRooms.Count == 0 || allRooms[0].Points == null || allRooms[0].Points.Count == 0)
                return;

            MeshDraft md = new MeshDraft() { name = "FloorMerged" };

            List<List<Vector2>> outputRoomInnerContours = new List<List<Vector2>>();
            List<List<Vector2>> outputBuildingOutsideContour = new List<List<Vector2>>();
            List<List<Vector2>> outputRoomNormalContours = new List<List<Vector2>>();
            List<List<Vector2>> outputRoomNormalContours2 = new List<List<Vector2>>();
            roomsContours = new List<List<Vector2>>();

            List<Vector2> subjectRoom = MathUtils.ConvertVector3To2(allRooms[0].InnerRoomPoints, MathUtils.PlanType.XZ);
            List<Vector2> subjectBuilding = MathUtils.ConvertVector3To2(allRooms[0].Points, MathUtils.PlanType.XZ);

            PathClipper roomClipper = new PathClipper();
            roomClipper.AddPath(subjectRoom, PolyType.ptSubject);

            PathClipper buildingClipper = new PathClipper();
            buildingClipper.AddPath(subjectBuilding, PolyType.ptSubject);
            roomsContours.Add(subjectBuilding);

            for (int i = 1; i < allRooms.Count; i++)
            {
                if (allRooms[i].InnerRoomPoints != null)
                {
                    subjectRoom = MathUtils.ConvertVector3To2(allRooms[i].InnerRoomPoints, MathUtils.PlanType.XZ);
                    roomClipper.AddPath(subjectRoom, PolyType.ptClip);
                }
                if (allRooms[i].Points != null)
                {
                    subjectBuilding = MathUtils.ConvertVector3To2(allRooms[i].Points, MathUtils.PlanType.XZ);
                    buildingClipper.AddPath(subjectBuilding, PolyType.ptClip);
                    roomsContours.Add(subjectBuilding);
                }
            }

            roomClipper.Clip(ClipType.ctUnion, ref outputRoomInnerContours);
            buildingClipper.Clip(ClipType.ctUnion, ref outputRoomNormalContours);

            var offsetter = new PathOffsetter();
            offsetter.AddPaths(outputRoomNormalContours);
            offsetter.Offset(ref outputRoomNormalContours2, 0);

            for (int i = 0; i < outputRoomNormalContours2.Count; i++)
            {
                List<List<Vector2>> temp = new List<List<Vector2>>();
                offsetter = new PathOffsetter(10);
                offsetter.AddPath(outputRoomNormalContours2[i]);
                offsetter.Offset(ref temp, AppController.Instance.exteriorWallThickness);
                outputBuildingOutsideContour.Add(temp[0]);
            }

            roomsContoursInner = outputRoomInnerContours;
            buildingContoursOuter = outputBuildingOutsideContour;
            buildingNormalContour = outputRoomNormalContours2;

        }

        /// <summary>
        /// Disables the collider by destroying it.
        /// </summary>
        public void DisableCollider()
        {
            if (wallsCol != null)
            {
                //wallsCol.enabled = false;
                Destroy(wallsCol);
            }
        }

        public void GenerateWalls(List<int> wallIndices)
        {
            if (buildingContoursOuter == null)
                return;

            MeshDraft md = new MeshDraft { name = "Walls" };

            float wallHeight = AppController.Instance.wallsHeight;
            float wallThickness = AppController.Instance.exteriorWallThickness;

            // For each outer contour (building shell)
            for (int c = 0; c < buildingContoursOuter.Count; c++)
            {
                List<Vector2> outerPoints = buildingContoursOuter[c];
                List<Vector2> normalPoints = buildingNormalContour[c];

                int count = outerPoints.Count;
                if (count < 2 || normalPoints.Count != count)
                    continue;

                // We do NOT close the loop: i goes 0..count-2
                for (int i = 0; i < count - 1; i++)
                {
                    // Only build walls whose index is explicitly enabled
                    if (!wallIndices.Contains(i))
                        continue;

                    // Inner (normal) points – used for opening selection & inside direction
                    Vector3 p0Inner = MathUtils.ConvertVector2To3(normalPoints[i], MathUtils.PlanType.XZ);
                    Vector3 p1Inner = MathUtils.ConvertVector2To3(normalPoints[i + 1], MathUtils.PlanType.XZ);

                    // Outer points – actual wall surface
                    Vector3 p0Outer = MathUtils.ConvertVector2To3(outerPoints[i], MathUtils.PlanType.XZ);
                    Vector3 p1Outer = MathUtils.ConvertVector2To3(outerPoints[i + 1], MathUtils.PlanType.XZ);

                    // Openings on this segment only
                    List<ProceduralRoom.GenericOpening> selectedOpenings =
                        ProceduralRoom.GetOpeningsBetweenPoints(openings, p0Inner, p1Inner, p0Outer, p1Outer);

                    // Main vertical wall panel (with holes)
                    MeshDraft wall = ProceduralRoom.CreateWallWithOpening(
                        p0Outer,
                        p1Outer,
                        wallHeight,
                        selectedOpenings,
                        inward: false,
                        thickness: wallThickness
                    );
                    md.Add(wall);

                    // -----------------------------
                    //  Compute inward direction in XZ (for thickness & caps)
                    // -----------------------------
                    Vector3 insideDir = p0Inner - p0Outer;
                    insideDir.y = 0f;
                    if (insideDir.sqrMagnitude > 1e-6f)
                    {
                        insideDir.Normalize();
                    }
                    else
                    {
                        // Fallback: if normalPoints == outerPoints, we can't know inside;
                        // in that case we skip thickness-based caps for safety.
                        insideDir = Vector3.zero;
                    }

                    // -----------------------------
                    //  Local top strip above this wall segment
                    // -----------------------------
                    if (insideDir != Vector3.zero && wallThickness > 0f)
                    {
                        Vector3 topOuter0 = p0Outer + Vector3.up * wallHeight;
                        Vector3 topOuter1 = p1Outer + Vector3.up * wallHeight;

                        Vector3 topInner0 = topOuter0 + insideDir * wallThickness;
                        Vector3 topInner1 = topOuter1 + insideDir * wallThickness;

                        // Simple 0–1 UVs; you can remap later if needed
                        Vector2 uv0 = new Vector2(0, 0);
                        Vector2 uv1 = new Vector2(1, 0);
                        Vector2 uv2 = new Vector2(1, 1);
                        Vector2 uv3 = new Vector2(0, 1);

                        md.AddQuad(topOuter0, topOuter1, topInner1, topInner0, true, uv0, uv1, uv2, uv3);
                    }

                    // -----------------------------
                    //  Vertical end caps where there is no adjacent wall
                    // -----------------------------
                    if (insideDir != Vector3.zero && wallThickness > 0f)
                    {
                        bool capLeft = (i == 0 || !wallIndices.Contains(i - 1));      // at p0
                        bool capRight = (i == count - 2 || !wallIndices.Contains(i + 1));      // at p1

                        // Left end cap (at p0)
                        if (capLeft)
                        {
                            Vector3 bOuter = p0Outer;
                            Vector3 bInner = p0Outer + insideDir * wallThickness;
                            Vector3 tOuter = bOuter + Vector3.up * wallHeight;
                            Vector3 tInner = bInner + Vector3.up * wallHeight;

                            Vector2 uv0 = new Vector2(0, 0);
                            Vector2 uv1 = new Vector2(0, 1);
                            Vector2 uv2 = new Vector2(1, 1);
                            Vector2 uv3 = new Vector2(1, 0);

                            // Quad closes the side of the wall
                            md.AddQuad(bOuter, tOuter, tInner, bInner, true, uv0, uv1, uv2, uv3);
                        }

                        // Right end cap (at p1)
                        if (capRight)
                        {
                            Vector3 bOuter = p1Outer;
                            Vector3 bInner = p1Outer + insideDir * wallThickness;
                            Vector3 tOuter = bOuter + Vector3.up * wallHeight;
                            Vector3 tInner = bInner + Vector3.up * wallHeight;

                            Vector2 uv0 = new Vector2(0, 0);
                            Vector2 uv1 = new Vector2(0, 1);
                            Vector2 uv2 = new Vector2(1, 1);
                            Vector2 uv3 = new Vector2(1, 0);

                            // Order flipped so normals face outward consistently
                            md.AddQuad(bInner, tInner, tOuter, bOuter, true, uv0, uv1, uv2, uv3);
                        }
                    }
                }
            }

            // ❌ We do NOT generate the global tessellated top cap anymore.
            // This avoids a cap spanning over "missing" walls / open sides.

            wallsMf.mesh = md.ToMesh();
        }

        /// <summary>
        /// Generates the walls of the building based on the contours.
        /// </summary>
        public void GenerateWalls()
        {
            HDLogger.Log("Procedural Building GenerateWalls buildingContoursOuter:" + buildingContoursOuter, HDLogger.LogCategory.Building);
            if (buildingContoursOuter == null)
                return;

            MeshDraft md = new MeshDraft { name = "Walls" };
            Vector3 extrusionNormal = Vector3.up;
            float extrusionSize = AppController.Instance.wallsHeight;

            Vector3 p0, p1, p0Outer, p1Outer;
            HDLogger.Log("Procedural Building GenerateWalls buildingContoursOuter.Count:" + buildingContoursOuter.Count, HDLogger.LogCategory.Building);
            for (int j = 0; j < buildingContoursOuter.Count; j++)
            {
                List<Vector2> outerPoints = buildingContoursOuter[j];
                List<Vector2> normalPoints = buildingNormalContour[j];

                if (outerPoints.Count == normalPoints.Count)
                    for (int i = 0; i < outerPoints.Count; i++)
                    {
                        p0 = MathUtils.ConvertVector2To3(normalPoints[i], MathUtils.PlanType.XZ);
                        p1 = MathUtils.ConvertVector2To3(normalPoints[(i + 1) % normalPoints.Count], MathUtils.PlanType.XZ);

                        p0Outer = MathUtils.ConvertVector2To3(outerPoints[i], MathUtils.PlanType.XZ);
                        p1Outer = MathUtils.ConvertVector2To3(outerPoints[(i + 1) % outerPoints.Count], MathUtils.PlanType.XZ);

                        List<ProceduralRoom.GenericOpening> selectedOpenings = ProceduralRoom.GetOpeningsBetweenPoints(openings, p0, p1, p0Outer, p1Outer);

                        MeshDraft wall = ProceduralRoom.CreateWallWithOpening(p0Outer, p1Outer, AppController.Instance.wallsHeight, selectedOpenings, false, AppController.Instance.exteriorWallThickness);
                        md.Add(wall);
                    }
            }
            Tessellator tessellator = new Tessellator();

            for (int i = 0; i < buildingContoursOuter.Count; i++)
                tessellator.AddContour(buildingContoursOuter[i]);
            for (int i = 0; i < roomsContoursInner.Count; i++)
                tessellator.AddContour(roomsContoursInner[i]);
            tessellator.Tessellate(normal: Vector3.back);

            MeshDraft wallsTopCap = tessellator.ToMeshDraft();
            wallsTopCap.uv = MathUtils.GenerateUVs(wallsTopCap.vertices, AppController.Instance.wallsHeight, AppController.Instance.wallsHeight, MathUtils.PlanType.XZ);

            wallsTopCap.Rotate(Quaternion.Euler(90, 0, 0));
            wallsTopCap.Move(Vector3.up * AppController.Instance.wallsHeight);
            md.Add(wallsTopCap);

            wallsMf.mesh = md.ToMesh();
        }
    }
}

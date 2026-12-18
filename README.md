# MeshSlice System

A small mesh slicing system for Unity. Drag the mouse across an object and the object is cut into two pieces along your drag line. The cut surface is closed, so the inside of the object does not look hollow. Both pieces get physics and fly apart a little.

This project was made as a prototype for immersive food cutting, for example cutting tofu on a cutting board. It does not use any external package. The slicing logic is written in plain C#.

![MeshSlice demo](demo.gif)

## Features

- Cut any convex mesh, such as a cube, sphere, tofu block, bread, or cheese.
- The cut surface is closed with a cap, so pieces look solid.
- Pieces can be cut again, because every piece is a normal mesh.
- Works on rotated and scaled objects, because the cut plane is converted to local space first.
- Pieces get a convex MeshCollider and a Rigidbody, then they are pushed apart.
- Only two scripts, no external package needed.

## How it works

There are two scripts in `Assets/Scripts`.

### MeshSlicer.cs

This is the brain of the system. It is a static class with one main function:

```csharp
bool ok = MeshSlicer.Slice(mesh, plane, out Mesh upper, out Mesh lower);
```

- `mesh` is the mesh you want to cut.
- `plane` is the cut plane in the local space of the mesh.
- `upper` and `lower` are the two new meshes.
- It returns `false` when the plane does not really cut the mesh.

Inside, every triangle of the mesh is checked against the plane. Triangles are split into an upper side and a lower side. Points that cross the plane are interpolated, so position, normal, and UV stay smooth. After that, all cut points are sorted around the center and a triangle fan closes the hole. This cap is why the inside of the cut looks solid.

### MouseSlicer.cs

This script controls the input.

1. Hold the left mouse button and drag. A line shows your cut.
2. Release the mouse button.
3. The script builds a cut plane from three world points taken from the camera rays.
4. It raycasts along your drag line to find objects that the line crosses.
5. Every found object is cut with `MeshSlicer.Slice`.
6. The first piece keeps the original object. The second piece is a clone.
7. Old colliders are removed, a convex MeshCollider is added, a Rigidbody is added if needed, and both pieces are pushed in opposite directions.

## How to use it in your own project

### 1. Copy the scripts

Copy these two files into your project, for example into `Assets/Scripts`:

- `MeshSlicer.cs`
- `MouseSlicer.cs`

### 2. Prepare the slicer object

1. Create an empty GameObject and name it `Slicer`.
2. Add the `MouseSlicer` component to it.
3. Create another empty GameObject and name it `Line`.
4. Add a `Line Renderer` component to `Line`. Set a small width, for example `0.02`, and give it a material with a clear color.
5. Drag `Line` into the `Line` field of `MouseSlicer`.
6. The `Cam` field can stay empty. The script will use `Camera.main`. Make sure your camera has the `MainCamera` tag.

### 3. Prepare an object that can be cut

1. Add a 3D object to the scene, for example a Cube. This will be your food.
2. Give it a material.
3. Make sure it has a Collider, for example a Box Collider. The raycast needs a collider to find the object.
4. A Rigidbody is optional. If the object has none, the script adds one after the first cut.
5. Put the object on a table or cutting board so the pieces do not fall forever.

For imported models, open the model import settings and enable `Read/Write`. Without it, Unity cannot read the mesh data and slicing will fail.

### 4. Play and cut

Press Play, hold the left mouse button, drag across the object, and release. The object is cut along your line and the two pieces separate.

## Inspector settings

These settings are on the `MouseSlicer` component.

| Setting | Meaning |
| --- | --- |
| Cam | The camera used for mouse rays. Empty means `Camera.main`. |
| Line | The Line Renderer that draws your drag line. |
| Sliceable Layers | Only objects on these layers can be cut. Use this so the table and floor are never cut. |
| Separate Force | How strong the two pieces are pushed apart. Default is `2`. |

Tip: put your food objects on their own layer, for example a layer named `Sliceable`, and set `Sliceable Layers` to only that layer.

## Use MeshSlicer from your own code

You do not need the mouse. You can cut with any plane, for example from a knife object, a sword swing, or a button.

```csharp
using UnityEngine;

public class KnifeCut : MonoBehaviour
{
    public GameObject target;

    public void Cut()
    {
        Transform tr = target.transform;
        MeshFilter mf = target.GetComponent<MeshFilter>();

        // Cut plane in local space. This example cuts horizontally
        // through the center of the object.
        Plane localPlane = new Plane(Vector3.up, Vector3.zero);

        if (!MeshSlicer.Slice(mf.sharedMesh, localPlane, out Mesh upper, out Mesh lower))
            return;

        GameObject other = Instantiate(target, tr.position, tr.rotation, tr.parent);
        other.transform.localScale = tr.localScale;

        SetupPiece(target, upper);
        SetupPiece(other, lower);
    }

    void SetupPiece(GameObject go, Mesh mesh)
    {
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        foreach (var col in go.GetComponents<Collider>())
            Destroy(col);

        var mc = go.AddComponent<MeshCollider>();
        mc.convex = true;
        mc.sharedMesh = mesh;

        if (!go.TryGetComponent(out Rigidbody rb))
            rb = go.AddComponent<Rigidbody>();
    }
}
```

Remember: the plane must be in the local space of the mesh. If your cut comes from world points, convert them first with `transform.InverseTransformPoint`, like `MouseSlicer` does.

## Limitations

Please read this before using the system in a bigger game.

- Best for convex shapes. The cap is built from cut points sorted around one center, so concave or complex shapes can get a wrong cap.
- One mesh only. Models made of many separate meshes, for example a burger with separate bun, meat, and lettuce, are not cut as one object.
- The cut surface uses the same material as the outside. There is no separate inside material yet.
- The mesh must be readable. Enable `Read/Write` on imported models.
- Slicing creates new meshes at runtime. For a prototype this is fine. For many cuts per second on mobile, you may need pooling or simpler meshes.

## Ideas to improve

- A different material for the inside of the cut, for example the inside of a watermelon.
- Cutting sound, crumbs, or juice particles when the cut happens.
- A knife model that follows the mouse instead of only a line.
- A minimum piece size, so tiny pieces are removed.
- Support for concave meshes and multi part models.

## Requirements

- Unity 6 was used to make this project. The scripts use only basic Unity API, so they should also work in Unity 2022 and newer.
- No external package is required. ProBuilder was used only to build the example scene shapes.

## License

Free to use for learning and prototypes. If you use it in your own project, a credit is appreciated.

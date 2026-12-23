from pathlib import Path
src=Path("work/move9")
dest=Path("UnityMCP/Assets/GameScreen")
p=(src/"AdventurePlayer.cs").read_text(encoding='utf8')
v=(src/"AdventureView.cs").read_text(encoding='utf8')
assert p==(dest/"AdventurePlayer.cs").read_text(encoding='utf8')
assert v==(dest/"AdventureView.cs").read_text(encoding='utf8')
p=p.replace("    Transform facing;","    Transform facing, head;")
p=p.replace('        model.name = "家豪";','''        model.name = "家豪";
        // The lowercase head joint moves with the skeleton. "Head" is a mesh.
        head = Array.Find(model.GetComponentsInChildren<Transform>(true), t => t.name == "head");''')
p=p.replace('        view.Place(sceneCamera.transform, focus, p.y - groundY);','''        Vector3 headCenter = head ? head.position + head.up * .05f : p + Vector3.up * 1.56f;
        view.Place(sceneCamera.transform, focus, p.y - groundY, p, headCenter);''')
v=v.replace('    const float ZoomLimit = .30f;', '''    const float RegularRange = .30f;
    const float CloseLimit = .80f;
    const float ShoulderDistance = DefaultDistance * (1f - RegularRange);
    // Calibrated for the hooded head and the 41 degree vertical field of view.
    const float PortraitDistance = 1.66f;
    Vector3 headOffset, headVelocity;
    bool hasHeadOffset;''')
v=v.replace('-ZoomLimit, ZoomLimit','-RegularRange, CloseLimit')
v=v[:v.index('    public void Place(')]+'''    public void Place(Transform camera, Vector3 pivot, float lift, Vector3 root, Vector3 headCenter)
    {
        // Keep the existing six wheel steps in each direction. The extra ten
        // steps toward the player change the apparent size by a similar ratio.
        float target = DefaultDistance * (1f - zoom);
        if (zoom > RegularRange)
        {
            float t = Mathf.InverseLerp(RegularRange, CloseLimit, zoom);
            target = ShoulderDistance * Mathf.Pow(PortraitDistance / ShoulderDistance, t);
        }
        distance = Mathf.SmoothDamp(distance, target, ref distanceVelocity, .105f);

        // Smooth only the animated offset. Running speed should have no effect
        // on how large the head appears or which side of the frame it lands on.
        Vector3 offset = headCenter - root;
        if (!hasHeadOffset) { headOffset = offset; hasHeadOffset = true; }
        headOffset = Vector3.SmoothDamp(headOffset, offset, ref headVelocity, .08f);
        headOffset = offset + Vector3.ClampMagnitude(headOffset - offset, .105f);
        float close = Mathf.InverseLerp(DefaultDistance, ShoulderDistance, distance);
        pivot.y += .6f * close * Mathf.Max(0, lift);
        float portrait = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ShoulderDistance, PortraitDistance, distance));
        Vector3 viewUp = Quaternion.Euler(Pitch, Yaw, 0) * Vector3.up;
        pivot = Vector3.Lerp(pivot, root + headOffset - viewUp * .19f, portrait);

        // Keep a low orbit clear of the ground, even during a push-up.
        float floorAngle = Mathf.Asin(Mathf.Clamp((.2f - pivot.y) / distance, -1, 1)) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(Mathf.Max(Pitch, floorAngle), Yaw, 0);
        camera.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
    }
}
'''
assert 'view.Place(sceneCamera.transform, focus, p.y - groundY, p, headCenter);' in p and 'head = Array.Find' in p
(dest/"AdventureView.cs").write_text(v,encoding="utf8")
(dest/"AdventurePlayer.cs").write_text(p,encoding="utf8")

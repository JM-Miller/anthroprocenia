namespace Anthro.Client;

public sealed partial class AnthroGame
{
    /*
    OPTIONAL ORIGINAL 3D LEADER SCENE - DISABLED

    Enable:
    1. Supply your own licensed, rigid (not skinned) models and textures.
    2. Compile them with a MonoGame Content Builder matching this framework/backend.
       Use ModelProcessor and BasicEffect-compatible materials. FBX filenames below
       describe source assets; Content.Load uses extensionless compiled asset names.
    3. Deploy the builder's output under Content/Models/Leaders/Aurelian and
       Content/Models/LeaderBackgrounds/Aurelian, relative to the executable.
       Each compiled asset must include its dependent textures/material output.
    4. Remove the CODE block's opening/closing comment delimiters, and uncomment
       LoadOptionalLeaderModels / DrawOptionalLeaderScene in AnthroGame.cs.
    5. Adjust positions/scales to your models' authored units and select a real
       diplomacy-screen condition before calling DrawOptionalLeaderScene.
       As provided, enabling its call displays the scene in the map viewport.

    Missing or incompatible assets throw explicitly and are recorded in crash.log.
    No original Civ VII files, model formats or animations are loaded.
    Animated/skinned leaders require your own animation player and compatible
    effects; this example deliberately renders static rigid models only.
    */

    /*
    private Microsoft.Xna.Framework.Graphics.Model? optionalLeader;
    private Microsoft.Xna.Framework.Graphics.Model? optionalLeaderBackground;

    private void LoadOptionalLeaderModels()
    {
        optionalLeader = Content.Load<Microsoft.Xna.Framework.Graphics.Model>(
            "Models/Leaders/Aurelian/leader");
        optionalLeaderBackground = Content.Load<Microsoft.Xna.Framework.Graphics.Model>(
            "Models/LeaderBackgrounds/Aurelian/courtyard");
    }

    private void DrawOptionalLeaderScene(
        Microsoft.Xna.Framework.Graphics.Viewport canvas, float scale)
    {
        if (optionalLeader is null || optionalLeaderBackground is null)
            throw new System.InvalidOperationException("Load the optional models before drawing.");

        var oldViewport = GraphicsDevice.Viewport;
        var oldDepth = GraphicsDevice.DepthStencilState;
        var oldBlend = GraphicsDevice.BlendState;
        var oldRasterizer = GraphicsDevice.RasterizerState;
        var oldSampler = GraphicsDevice.SamplerStates[0];
        try
        {
            GraphicsDevice.Viewport = new Microsoft.Xna.Framework.Graphics.Viewport(
                canvas.X + (int)(MapArea.X * scale), canvas.Y + (int)(MapArea.Y * scale),
                Math.Max(1, (int)(MapArea.Width * scale)), Math.Max(1, (int)(MapArea.Height * scale)));
            GraphicsDevice.DepthStencilState = Microsoft.Xna.Framework.Graphics.DepthStencilState.Default;
            GraphicsDevice.BlendState = Microsoft.Xna.Framework.Graphics.BlendState.Opaque;
            GraphicsDevice.RasterizerState = Microsoft.Xna.Framework.Graphics.RasterizerState.CullNone;
            GraphicsDevice.SamplerStates[0] = Microsoft.Xna.Framework.Graphics.SamplerState.LinearWrap;
            GraphicsDevice.Clear(Microsoft.Xna.Framework.Graphics.ClearOptions.DepthBuffer,
                Microsoft.Xna.Framework.Color.Transparent, 1f, 0);

            var view = Microsoft.Xna.Framework.Matrix.CreateLookAt(
                new Microsoft.Xna.Framework.Vector3(0, 1.6f, 5),
                new Microsoft.Xna.Framework.Vector3(0, 1.1f, 0),
                Microsoft.Xna.Framework.Vector3.Up);
            var projection = Microsoft.Xna.Framework.Matrix.CreatePerspectiveFieldOfView(
                Microsoft.Xna.Framework.MathHelper.PiOver4,
                GraphicsDevice.Viewport.AspectRatio, .1f, 100f);

            DrawOptionalModel(optionalLeaderBackground,
                Microsoft.Xna.Framework.Matrix.CreateTranslation(0, 0, -2), view, projection);
            DrawOptionalModel(optionalLeader, Microsoft.Xna.Framework.Matrix.Identity, view, projection);
        }
        finally
        {
            GraphicsDevice.Viewport = oldViewport;
            GraphicsDevice.DepthStencilState = oldDepth;
            GraphicsDevice.BlendState = oldBlend;
            GraphicsDevice.RasterizerState = oldRasterizer;
            GraphicsDevice.SamplerStates[0] = oldSampler;
        }
    }

    private static void DrawOptionalModel(Microsoft.Xna.Framework.Graphics.Model model,
        Microsoft.Xna.Framework.Matrix world, Microsoft.Xna.Framework.Matrix view,
        Microsoft.Xna.Framework.Matrix projection)
    {
        var bones = new Microsoft.Xna.Framework.Matrix[model.Bones.Count];
        model.CopyAbsoluteBoneTransformsTo(bones);
        foreach (var mesh in model.Meshes)
        {
            foreach (var material in mesh.Effects)
            {
                if (material is not Microsoft.Xna.Framework.Graphics.BasicEffect lighting)
                    throw new System.InvalidOperationException("This example requires BasicEffect materials.");
                lighting.World = bones[mesh.ParentBone.Index] * world;
                lighting.View = view;
                lighting.Projection = projection;
                lighting.EnableDefaultLighting();
                lighting.PreferPerPixelLighting = true;
                lighting.Alpha = 1;
            }
            mesh.Draw();
        }
    }
    */

    // Optional music and sound now live exclusively in OptionalAudio.cs.
}

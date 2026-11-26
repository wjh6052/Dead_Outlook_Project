using System.Collections.Generic;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ASP.Scripts.Editor
{
    partial class ASPCharacterPanelEditor : UnityEditor.Editor
    {
        partial void DrawASPExtraShadowReceivedInfo(VisualElement root, ASPCharacterPanel characterPanel)
        {
            var shadowReceivedFoldout = new Foldout
            {
                text = "Depth Offset Shadow",
                value = false,
            };
            shadowReceivedFoldout.style.fontSize = 15;

            var titleContainer = new VisualElement();
            titleContainer.style.justifyContent = Justify.SpaceBetween;
            titleContainer.style.alignSelf = Align.Stretch;
            titleContainer.style.alignItems = Align.Auto;
            titleContainer.style.flexDirection = FlexDirection.Row;
            shadowReceivedFoldout.Add(titleContainer);

            var materialLabel = new Label("Material");
            materialLabel.style.width = new StyleLength(new Length(50, LengthUnit.Percent));
            titleContainer.Add(materialLabel);

            var offsetShadowLabel = new Label("Depth Offset Shadow");
            offsetShadowLabel.style.whiteSpace = new StyleEnum<WhiteSpace>(WhiteSpace.Normal);
            offsetShadowLabel.style.width = new StyleLength(new Length(45, LengthUnit.Percent));
            titleContainer.Add(offsetShadowLabel);

            var materialList = new List<Material>();
            foreach (var renderer in characterPanel.GetComponentsInChildren<Renderer>())
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null)
                        continue;
                    if (!(material.shader.name.Equals("ASP/Character") || material.shader.name.Equals("ASP/Eye")) ||
                        material.shader.name.Contains("Hidden"))
                        continue;
                    if (materialList.Contains(material))
                        continue;

                    materialList.Add(material);
                    var item = new VisualElement();
                    item.style.justifyContent = Justify.SpaceBetween;
                    item.style.alignSelf = Align.Stretch;
                    item.style.alignItems = Align.Auto;
                    item.style.flexDirection = FlexDirection.Row;

                    var materialField = new ObjectField
                    {
                        value = material,
                    };
                    materialField.style.width = new StyleLength(new Length(50, LengthUnit.Percent));
                    materialField.SetEnabled(true);
                    item.Add(materialField);

                    var offsetShadowButton = new Button
                    {
                        name = "OffsetShadow",
                    };
                    offsetShadowButton.style.width = new StyleLength(new Length(45, LengthUnit.Percent));
                    item.Add(offsetShadowButton);

                    void RefreshButton(bool enabled)
                    {
                        offsetShadowButton.style.backgroundColor =
                            enabled ? new Color(0.2f, 0.6f, 0.2f) : Color.grey;
                        offsetShadowButton.text = enabled ? "Received" : "Not Received";
                    }

                    var receivesOffsetShadow = material.GetFloat("_ReceiveOffsetedDepthMap") > 0 &&
                                               material.IsKeywordEnabled("_RECEIVE_OFFSETED_SHADOW_ON");
                    RefreshButton(receivesOffsetShadow);

                    offsetShadowButton.RegisterCallback<RefreshColorEvent>(evt =>
                    {
                        SetPropertyFloat(material, "_ReceiveOffsetedDepthMap", evt.State);
                        SetKeyword(material, "_RECEIVE_OFFSETED_SHADOW_ON", evt.State);
                        RefreshButton(evt.State);
                    });

                    offsetShadowButton.RegisterCallback<ClickEvent>(_ =>
                    {
                        var newValue = !(material.GetFloat("_ReceiveOffsetedDepthMap") > 0);
                        SetPropertyFloat(material, "_ReceiveOffsetedDepthMap", newValue);
                        SetKeyword(material, "_RECEIVE_OFFSETED_SHADOW_ON", newValue);
                        RefreshButton(newValue);
                    });

                    shadowReceivedFoldout.Add(item);
                }
            }

            var applyAllContainer = new VisualElement();
            applyAllContainer.style.justifyContent = Justify.FlexEnd;
            applyAllContainer.style.alignSelf = Align.Stretch;
            applyAllContainer.style.alignItems = Align.FlexEnd;
            applyAllContainer.style.marginTop = 10;
            applyAllContainer.style.flexDirection = FlexDirection.Row;

            var applyAllBehaviour = new PopupField<string>("", new List<string> { "Received", "Not Received" }, 0);
            applyAllBehaviour.style.width = new StyleLength(new Length(22, LengthUnit.Percent));
            applyAllContainer.Add(applyAllBehaviour);

            var applyAllButton = new Button
            {
                text = "Apply All",
            };
            applyAllButton.style.backgroundColor = new StyleColor(new Color(0.2f, 0.2f, 0.8f));
            applyAllButton.style.width = new StyleLength(new Length(22, LengthUnit.Percent));
            applyAllButton.RegisterCallback<ClickEvent>(_ =>
            {
                foreach (var button in shadowReceivedFoldout.Query<Button>("OffsetShadow").ToList())
                {
                    using var refreshEvent = RefreshColorEvent.GetPooled(applyAllBehaviour.index == 0);
                    refreshEvent.target = button;
                    button.SendEvent(refreshEvent);
                }
            });
            applyAllContainer.Add(applyAllButton);
            shadowReceivedFoldout.Add(applyAllContainer);

            root.Add(shadowReceivedFoldout);
        }
    }
}

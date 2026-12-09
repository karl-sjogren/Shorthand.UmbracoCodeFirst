---
sidebar_position: 5
title: "Tabs, groups and validation"
---

# Tabs, groups and validation

A Blog Post has content that editors fill in every time and settings they rarely touch. This step
puts them on separate tabs, groups the publishing settings, and validates a URL field.

## Tabs and groups

`UCFTab` places a property on a tab and `UCFGroup` places it in a group. Both take the display name
and an optional sort order. When a property has both, the group is created inside the tab:

```csharp snippet="Site/Models/Documents/BlogPost.cs#blog-post-settings" title="Models/Documents/BlogPost.cs"
```

**Hide from listing** uses `UCFGroup("Visibility", 20)` directly: a **Visibility** group, sorted
after the **Publishing** group, on the **Settings** tab. Aliases are derived from the names, like
everywhere else, and a group's alias only has to be unique within its tab.

## Shared layout attributes

The other properties use `ContentTab`, `SettingsTab` and `PublishingGroup`. Writing
`[UCFTab("Content", 0)]` on every property repeats the name and sort order, and a typo would create a
second tab. So when the same tab or group appears on more than one property of a type, the analyzer
reports [UCF102](../analyzers/ucf102.md), and its code fix **Create shared tab attribute** moves the
arguments into an attribute of your own:

```csharp snippet="Site/Models/Documents/LayoutAttributes.cs#layout-attributes" title="Models/Documents/LayoutAttributes.cs"
```

`UCFTabAttribute`, `UCFGroupAttribute` and `UCFValidationAttribute` are not sealed so that you can
derive from them. The generator reads the arguments passed to the base constructor, which may be
constants or parameters of the derived attribute's own constructor. An explicit alias
is assigned in the constructor body, as in `PublishingGroupAttribute`; never pass it as a constructor
argument. Because the attributes are ordinary classes, one declaration can be used on every type in
the site: the SEO fields later use `SeoTab`, which gives them a tab sorted after everything else.

## Validation

`UCFValidation` sets a regular expression and an optional message. The SEO fields that every page
gets later include a canonical URL that must be absolute:

```csharp snippet="Site/Models/Documents/SeoComposition.cs#canonical-url" title="Models/Documents/SeoComposition.cs"
```

`AbsoluteUrlValidation` is the derived attribute from `LayoutAttributes.cs` above:

```csharp snippet="Site/Models/Documents/LayoutAttributes.cs#absolute-url-validation" title="Models/Documents/LayoutAttributes.cs"
```

Using `UCFValidation` directly is fine for a one-off rule; the Customer Member Type validates its
phone number that way. When the same expression is used on several properties,
[UCF103](../analyzers/ucf103.md) suggests a shared attribute, like UCF102 does for layout.

Together with `Mandatory`, `MandatoryMessage` and `LabelOnTop` from the
[previous step](document-types.md), this covers the property options Umbraco shows under
**Property settings** in the Document Type editor.

## Run the site

Restart the site and open a Blog Post in **Content**. The Content and Settings tabs are there, and the
Settings tab has the Publishing and Visibility groups.

![A Blog Post in the content editor with the Content and Settings tabs, Settings selected](/img/screenshots/content-blog-post-settings.png)

In **Settings > Document Types > Blog Post** the same tabs and groups appear in the Design view.

## Gotchas

- **Declarations of the same group must agree.** Two properties that use the same group alias on the
  same tab must use the same name and sort order. A derived attribute avoids mistakes by construction.
- **Manual changes to layout.** Code First moves its own properties to the tab and group the code
  declares, and updates the names and sort orders of its tabs and groups. It does not turn an existing
  group into a tab (or the other way around) while that group holds properties or groups added in the
  backoffice; synchronization reports a conflict instead.
- **Removing a tab or group from code** leaves it in Umbraco. Empty obsolete tabs and groups are
  removed by the [cleanup](backoffice-and-cleanup.md) action.

See [`UCFTab`](../api/attributes/ucf-tab.md), [`UCFGroup`](../api/attributes/ucf-group.md) and
[`UCFValidation`](../api/attributes/ucf-validation.md).

Next: [Element Types and blocks](element-types-and-blocks.md).

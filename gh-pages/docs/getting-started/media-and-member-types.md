---
sidebar_position: 10
title: "Media Types and Member Types"
---

# Media Types and Member Types

Photos on the site need an alternative text and a credit, which Umbraco's built-in Image Media Type
does not have. And the company wants customers to sign in. This step adds a **Photo** Media Type and
a **Customer** Member Type.

## A Photo Media Type

Media Types use `UCFMedia`. The credit fields go in a composition so other Media Types can reuse them:

```csharp snippet="Site/Models/Media/Photo.cs#photo" title="Models/Media/Photo.cs"
```

- **`UCFMedia`** has the common type settings (`Icon`, `Alias`, `Variations`) plus `AllowAsRoot` and
  `AllowedChildAliases`, like a Document Type, but no templates.
- **The file property** must have the alias `umbracoFile`, because that is where Umbraco stores an
  uploaded file. The display name is "File", so `Alias = "umbracoFile"` sets the alias explicitly.
- **Composition** works as for Document Types: `UCFComposite(typeof(MediaCredit))` adds the credit
  fields, and `MediaCredit` must be a Media Type too.
- **The properties are ordinary C# properties**, not `partial`: no published model is generated for
  Media Types.

The file property uses an Image Cropper Data Type with the crops the site needs, so its type is
`ImageCropperValue`, the type the Image Cropper returns:

```csharp snippet="Site/Models/DataTypes/EditorDataTypes.cs#photo-file-data-type" title="Models/DataTypes/EditorDataTypes.cs"
```

The generator still adds a `PropertyAliases` class, so `Photo.PropertyAliases.AltText` is the alias
of the alternative text. Note that the constant is named after the C# property, while the alias is
derived from the display name: `"alternativeText"`.

## A Customer Member Type

Member Types use `UCFMember`. Member properties have three settings of their own, which live on
`UCFMemberProperty`, a `UCFProperty` that is only valid on Member Types:

```csharp snippet="Site/Models/Members/Customer.cs#customer" title="Models/Members/Customer.cs"
```

- **`MemberCanEdit`** lets members change the value on their own profile.
- **`MemberCanView`** shows the value on the member's profile.
- **`IsSensitive`** marks the value as sensitive data: backoffice users outside the
  **Sensitive data** user group see it hidden and cannot export it.

All three default to `false`. Synchronization sets them to the declared values every time, so
switching a property from `UCFMemberProperty` back to `UCFProperty` turns them off again.
`UCFMemberProperty` on a Document, Element or Media Type is reported by
[UCF129](../analyzers/ucf129.md), with a code fix that changes it to `UCFProperty`.

The phone number uses `UCFValidation` directly, as described in
[Tabs, groups and validation](layout-and-validation.md).

## Run the site

Restart the site. **Settings > Media Types** has **Photo** and a **Compositions** folder with
**Media credit**; **Settings > Member Types** has **Customer**. In **Media**, create a **Photo** at the
root and upload an image to its File field: the crops, alternative text and credit fields are there.

![A Photo media item with the Photo and Credit groups](/img/screenshots/media-photo.png)

In **Members**, create a Customer and look at the property settings in the Member Type editor: Phone
and Newsletter can be edited by the member, Date of birth is sensitive.

![The Customer Member Type with the member property settings](/img/screenshots/member-type-customer.png)

On the Code First page they appear on the **Media types** and **Member types** tabs.

## Gotchas

- **Reading media and member values.** There is no `Photo` published model. Read values through
  Umbraco's APIs with the generated constants, for example
  `media.Value<string>(Photo.PropertyAliases.AltText)`.
- **Keep the classes public and top-level.** Like every declaration class, a Media or Member Type must
  be a `public` class directly in a namespace, not nested in another class and not generic;
  [UCF135](../analyzers/ucf135.md) reports any other shape.
- **Picking photos.** The Image picker from the [Element Types](element-types-and-blocks.md) step
  does not limit the Media Types it accepts, so editors can pick Photos as well as Umbraco's own
  Images. Media Type keys are only known once the types exist in Umbraco, so `AcceptedMediaTypeKeys`
  takes keys, not code-first aliases.

See [`UCFMedia`](../api/attributes/ucf-media.md), [`UCFMember`](../api/attributes/ucf-member.md) and
[`UCFMemberProperty`](../api/attributes/ucf-member-property.md).

Next: [Collections and history cleanup](collections-and-history-cleanup.md).

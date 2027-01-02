# Signs on photos

`VietnamNest.Shop/Mockups` draws a sign on a photo of the customer's house; `OpenNest/Product/Pages/Mockups` is its window, opened from the sign page.

## Size and perspective

- Four corners (`WallFrame`) mark a level rectangle on the wall. They fix the wall exactly; `KnownLength` (the ruler) gives the scale.
- How high the frame is for its width also needs the lens. `WallView` takes it from the photo's EXIF note (35 mm equivalent), else from the corners when they run together in both directions, else assumes a 26 mm phone lens. A photo sent over Zalo has lost its note: on the test street a lens of 23 to 29 mm then puts the height off by less than 3 percent. `FrameAspect` holds the correction when the shop types the frame's other true side; moving a corner or the ruler drops it.
- Without a ruler length the sign is given 80 percent of the frame and every text says that the size is a guess.
- Letters keep their true depth, drawn from where the camera stood. A sign dragged to another size changes `SignMockup.Scale`, never the order, until the shop says so (`SignResize`).

## Drawing

- `SampleGrid` finds the surface in front at 16 places a pixel; `SignShader` gives it its color; `WallLight` holds shade by day and the glow at night as rasters over the wall. All sums are done in linear light.
- At night `NightPhoto` darkens the photo and finds the sky; the glow is multiplied with the daytime wall, so bricks show in it.
- By day, pixels outside the sign's shade stay as they were, to the bit.
- Twelve megapixels must draw in under three seconds (`MockupSpeedTests`).

## Files

- `PhotoStore` keeps photos in `don-hang/anh`, named after their content and never changed. They are written again on import, upright and at most 4096 pixels long, which also drops the place where they were taken. Backups take them along.
- `Order.Mockups` holds the corners, ruler, place and brush strokes in the photo's pixels. Finished pictures are drawn when asked for and never stored in the order.

To look at results, `MockupDialogTests` writes every kind of sign by day and night to `SHOP_SHOTS`.

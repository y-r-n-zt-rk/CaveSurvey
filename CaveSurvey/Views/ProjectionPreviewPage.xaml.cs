using System.Text;
using CaveSurvey.Models;

namespace CaveSurvey.Views;

public partial class ProjectionPreviewPage : ContentPage
{
    private bool _isClosing;

    public ProjectionPreviewPage(
        CaveProjection projection)
    {
        InitializeComponent();

        ProjectionTitle.Text =
            projection.Name;

        ProjectionDate.Text =
            $"Captured: {projection.CreatedAt:g}";

        string base64 = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(
                projection.SvgContent));

        string html = $$"""
                        <!DOCTYPE html>
                        <html>
                        <head>

                            <meta charset="utf-8">

                            <meta
                                name="viewport"
                                content="width=device-width,
                                         initial-scale=1">

                            <style>

                                html, body {
                                    margin: 0;
                                    width: 100%;
                                    height: 100%;
                                    background: white;
                                }

                                body {
                                    display: flex;
                                    align-items: center;
                                    justify-content: center;
                                }

                                img {
                                    display: block;
                                    width: 100%;
                                    height: 100%;
                                    object-fit: contain;
                                }

                            </style>

                        </head>

                        <body>

                            <img
                                src="data:image/svg+xml;base64,{{base64}}"
                                alt="Cave projection">

                        </body>
                        </html>
                        """;

        PreviewWebView.Source =
            new HtmlWebViewSource
            {
                Html = html
            };
    }

    private async void CloseClicked(
        object? sender,
        EventArgs e)
    {
        if (_isClosing)
            return;

        _isClosing = true;

        try
        {
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Navigation error",
                ex.Message,
                "OK");
        }
        finally
        {
            _isClosing = false;
        }
    }
}
/// Frontend entry point: mount the App into the #app div.
module WrenHello.Frontend.Main

open Browser.Dom
open Partas.Solid
open WrenHello.Frontend

render ((fun () -> App.App ()), document.getElementById "app")

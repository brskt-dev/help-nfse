import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Ambiente } from './core/ambiente';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `
    <div class="aviso-simulacao" [class.homologacao]="!ambiente.simulacao()" role="alert">{{ ambiente.aviso() }}</div>
    <router-outlet />
  `,
})
export class App {
  protected readonly ambiente = inject(Ambiente);
}

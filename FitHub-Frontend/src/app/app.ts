import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';

import { AuthService } from './auth/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly logoutError = signal('');

  ngOnInit() {
    this.auth.loadCurrentUser().subscribe();
  }

  logOut() {
    this.logoutError.set('');

    this.auth.logout().subscribe({
      error: () => this.logoutError.set("We couldn't log you out. Please refresh and try again.")
    });
  }
}
